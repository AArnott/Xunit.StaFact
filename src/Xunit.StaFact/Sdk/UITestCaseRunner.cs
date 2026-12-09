// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the Ms-PL license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Xunit.Sdk;

public class UITestCaseRunner : XunitTestCaseRunnerBase<UITestCaseRunnerContext, IXunitTestCase, IXunitTest>
{
    private readonly UISettingsAttribute settings;
    private readonly ThreadRental threadRental;

    /// <summary>
    /// Initializes a new instance of the <see cref="UITestCaseRunner"/> class.
    /// </summary>
    /// <param name="settings">The settings to use for this test case.</param>
    /// <param name="threadRental">The <see cref="ThreadRental"/> instance to use.</param>
    internal UITestCaseRunner(
        UISettingsAttribute settings,
        ThreadRental threadRental)
    {
        this.settings = settings;
        this.threadRental = threadRental;
    }

    public async ValueTask<RunSummary> Run(
       IXunitTestCase testCase,
       IMessageBus messageBus,
       ExceptionAggregator aggregator,
       CancellationTokenSource cancellationTokenSource,
       string displayName,
       string? skipReason,
       ExplicitOption explicitOption,
       object?[] constructorArguments,
       ParallelMode parallelMode,
       ExecutionScheduler scheduler,
       FixtureMappingManager methodFixtureMappings)
    {
        if (testCase is null)
        {
            throw new ArgumentNullException(nameof(testCase));
        }

        // This code comes from XunitRunnerHelper.RunXunitTestCase,
        // and it's centralized here just so we don't have to duplicate
        // it in both `UITestCase` and `UITheoryTestCase`.
        IReadOnlyCollection<IXunitTest> tests = await aggregator.RunAsync(testCase.CreateTests, []);

        if (aggregator.ToException() is Exception ex)
        {
            if (ex.Message.StartsWith(DynamicSkipToken.Value, StringComparison.Ordinal))
            {
                return XunitRunnerHelper.SkipTestCases(
                    messageBus,
                    cancellationTokenSource,
                    (ITestCase[])[testCase],
                    ex.Message.Substring(DynamicSkipToken.Value.Length),
                    sendTestCaseMessages: false);
            }
            else
            {
                return XunitRunnerHelper.FailTestCases(
                    messageBus,
                    cancellationTokenSource,
                    (ITestCase[])[testCase],
                    ex,
                    sendTestCaseMessages: false);
            }
        }

        await using UITestCaseRunnerContext ctxt = new(
            this.settings,
            this.threadRental,
            testCase,
            tests,
            explicitOption,
            messageBus,
            aggregator,
            displayName,
            skipReason,
            cancellationTokenSource,
            parallelMode,
            scheduler,
            constructorArguments,
            methodFixtureMappings);

        await ctxt.InitializeAsync();

        return await this.Run(ctxt);
    }

    internal static ValueTask<RunSummary> Run(
        IXunitTestCase testCase,
        SyncContextAdapter adapter,
        UISettingsAttribute settings,
        ExplicitOption explicitOption,
        IMessageBus messageBus,
        object?[] constructorArguments,
        ExceptionAggregator aggregator,
        CancellationTokenSource cancellationTokenSource,
        ParallelMode parallelMode,
        ExecutionScheduler scheduler,
        FixtureMappingManager methodFixtureMappings)
    {
        Task<RunSummary> task = Task.Run(
            async () =>
            {
                UIThreadFixtureBase? sharedThreadFixture = GetSharedThreadFixture(constructorArguments, adapter);
                ThreadRental? ownedThreadRental = null;
                try
                {
                    ThreadRental threadRental = sharedThreadFixture?.ThreadRental
                        ?? (ownedThreadRental = await ThreadRental.CreateAsync(adapter, testCase.TestMethod));

                    // Keep timeout reporting independent of a blocked UI thread.
                    if (testCase.Timeout <= 0 || Debugger.IsAttached)
                    {
                        await threadRental.SynchronizationContext;
                    }

                    var runner = new UITestCaseRunner(settings, threadRental);
                    return await runner.Run(
                        testCase,
                        messageBus,
                        aggregator,
                        cancellationTokenSource,
                        testCase.TestCaseDisplayName,
                        testCase.SkipReason,
                        explicitOption,
                        constructorArguments,
                        parallelMode,
                        scheduler,
                        methodFixtureMappings);
                }
                finally
                {
                    if (ownedThreadRental is not null)
                    {
                        if (testCase.Timeout > 0 && !Debugger.IsAttached)
                        {
                            // Cleanup must run on the UI thread without delaying timeout reporting.
                            ownedThreadRental.SynchronizationContext.Post(
                                _ =>
                                {
                                    try
                                    {
                                        ownedThreadRental.Dispose();
                                    }
                                    catch (Exception ex)
                                    {
                                        IXunitTestMethod testMethod = testCase.TestMethod;
                                        IXunitTestClass testClass = testMethod.TestClass;
                                        IXunitTestCollection testCollection = testClass.TestCollection;
                                        if (!messageBus.QueueMessage(TestCaseCleanupFailure.FromException(
                                            ex,
                                            testCollection.TestAssembly.UniqueID,
                                            testCollection.UniqueID,
                                            testClass.UniqueID,
                                            testMethod.UniqueID,
                                            testCase.UniqueID)))
                                        {
                                            cancellationTokenSource.Cancel();
                                        }
                                    }
                                },
                                null);
                        }
                        else
                        {
                            ownedThreadRental.Dispose();
                        }
                    }
                }
            },
            cancellationTokenSource.Token);

        // We need to block the XUnit thread to ensure its concurrency throttle is effective.
        // See https://github.com/AArnott/Xunit.StaFact/pull/55#issuecomment-826187354 for details.
        return new(task.GetAwaiter().GetResult());
    }

    protected async override ValueTask<RunSummary> RunTest(UITestCaseRunnerContext ctxt, IXunitTest test)
    {
        if (ctxt is null)
        {
            throw new ArgumentNullException(nameof(ctxt));
        }

        if (test is null)
        {
            throw new ArgumentNullException(nameof(test));
        }

        RunSummary result = default;
        for (int i = 0; i < this.settings.MaxAttempts; i++)
        {
            bool finalAttempt = i == this.settings.MaxAttempts - 1;
            RunSummary summary = await this.RunTestAttempt(ctxt, test, finalAttempt);
            result.Aggregate(summary);
            if (summary.Failed == 0)
            {
                break;
            }
        }

        return result;
    }

    private static UIThreadFixtureBase? GetSharedThreadFixture(object?[] constructorArguments, SyncContextAdapter adapter)
    {
        UIThreadFixtureBase[] sharedThreadFixtures = constructorArguments.OfType<UIThreadFixtureBase>().ToArray();
        UIThreadFixtureBase? sharedThreadFixture = sharedThreadFixtures.FirstOrDefault();
        if (sharedThreadFixtures.Any(fixture => !ReferenceEquals(fixture, sharedThreadFixture)))
        {
            throw new InvalidOperationException("A UI test class may receive only one shared UI thread fixture.");
        }

        if (sharedThreadFixture is not null && !ReferenceEquals(sharedThreadFixture.SyncContextAdapter, adapter))
        {
            throw new InvalidOperationException(
                $"The {sharedThreadFixture.GetType().FullName} fixture is not compatible with this test's synchronization context.");
        }

        return sharedThreadFixture;
    }

    private async ValueTask<RunSummary> RunTestAttempt(UITestCaseRunnerContext ctxt, IXunitTest test, bool finalAttempt)
    {
        bool useUIThread = test.Timeout <= 0 || Debugger.IsAttached;
        if (useUIThread)
        {
            await ctxt.ThreadRental.SynchronizationContext;
        }

        CultureInfo? originalCulture = null;
        CultureInfo? originalUICulture = null;
        try
        {
            if (this.settings.Culture is not null)
            {
                originalCulture = CultureInfo.CurrentCulture;
                originalUICulture = CultureInfo.CurrentUICulture;
                CultureInfo culture = new(this.settings.Culture, useUserOverride: false);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
            }

            return await UITestRunner.Instance.Run(
                ctxt.Settings,
                ctxt.ThreadRental,
                test,
                finalAttempt ? ctxt.MessageBus : new FilteringMessageBus(ctxt.MessageBus),
                ctxt.ConstructorArguments,
                ctxt.ExplicitOption,
                ctxt.Aggregator.Clone(),
                ctxt.CancellationTokenSource,
                ctxt.BeforeAfterTestAttributes,
                ctxt.ParallelMode,
                ctxt.Scheduler,
                ctxt.CaseFixtureMappings);
        }
        finally
        {
            if (originalCulture is not null && originalUICulture is not null)
            {
                if (useUIThread)
                {
                    await ctxt.ThreadRental.SynchronizationContext;
                }

                CultureInfo.CurrentCulture = originalCulture;
                CultureInfo.CurrentUICulture = originalUICulture;
            }
        }
    }

    private sealed class FilteringMessageBus : IMessageBus
    {
        private readonly IMessageBus messageBus;

        public FilteringMessageBus(IMessageBus messageBus)
        {
            this.messageBus = messageBus;
        }

        public void Dispose()
        {
            this.messageBus.Dispose();
        }

        public bool QueueMessage(IMessageSinkMessage message)
        {
            if (message is ITestFailed testFailed)
            {
                message = ReportFailure("Test", testFailed);
            }
            else if (message is ITestCleanupFailure testCleanupFailure)
            {
                message = ReportFailure("Test cleanup", testCleanupFailure);
            }

            return this.messageBus.QueueMessage(message);

            static IMessageSinkMessage ReportFailure<T>(string header, T message)
                where T : ITestMessage, IErrorMetadata
            {
                // This test will run again; report it as skipped instead of failed.
                StringBuilder failures = new();
                failures.AppendLine($"{header} failed and will automatically retry. Failure details follow:");

                for (int i = 0; i < message.Messages.Length; i++)
                {
                    failures.AppendLine(message.Messages[i]);
                    failures.AppendLine(message.StackTraces[i]);
                }

                IExecutionMetadata? executionMetadata = message as IExecutionMetadata;
                ITestResultMessage? testResultMessage = message as ITestResultMessage;
                return new TestSkipped
                {
                    Reason = failures.ToString(),
                    AssemblyUniqueID = message.AssemblyUniqueID,
                    TestCollectionUniqueID = message.TestCollectionUniqueID,
                    TestClassUniqueID = message.TestClassUniqueID,
                    TestMethodUniqueID = message.TestMethodUniqueID,
                    TestUniqueID = message.TestUniqueID,
                    TestCaseUniqueID = message.TestCaseUniqueID,
                    Output = executionMetadata?.Output ?? string.Empty,
                    Warnings = executionMetadata?.Warnings ?? [],
                    ExecutionTime = executionMetadata?.ExecutionTime ?? 0,
                    FinishTime = testResultMessage?.FinishTime ?? DateTimeOffset.Now,
                };
            }
        }
    }
}
