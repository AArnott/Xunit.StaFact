// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the Ms-PL license. See LICENSE file in the project root for full license information.

using System.ComponentModel;

namespace Xunit.Sdk;

public class UIDelayEnumeratedTestCase : XunitDelayEnumeratedTheoryTestCase, ISelfExecutingXunitTestCase
{
    private UISettingsAttribute settings = UISettingsAttribute.CreateDefault();
    private UITestCase.SyncContextType synchronizationContextType;

    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete("Called by the de-serializer; should only be called by deriving classes for de-serialization purposes")]
    public UIDelayEnumeratedTestCase()
    {
    }

    internal UIDelayEnumeratedTestCase(
        UISettingsAttribute settings,
        UITestCase.SyncContextType synchronizationContextType,
        IXunitTestMethod testMethod,
        string testCaseDisplayName,
        string uniqueID,
        bool @explicit,
        bool skipTestWithoutData,
        Type[]? skipExceptions = null,
        string? skipReason = null,
        Type? skipType = null,
        string? skipUnless = null,
        string? skipWhen = null,
        Dictionary<string, HashSet<string>>? traits = null,
        string? sourceFilePath = null,
        int? sourceLineNumber = null,
        int? timeout = null)
        : base(testMethod, testCaseDisplayName, uniqueID, @explicit, skipTestWithoutData, skipExceptions, skipReason, skipType, skipUnless, skipWhen, traits, sourceFilePath, sourceLineNumber, timeout)
    {
        this.settings = settings;
        this.synchronizationContextType = synchronizationContextType;
    }

    public ValueTask<RunSummary> Run(
       ExplicitOption explicitOption,
       IMessageBus messageBus,
       object?[] constructorArguments,
       ExceptionAggregator aggregator,
       CancellationTokenSource cancellationTokenSource,
       ParallelMode parallelMode,
       ExecutionScheduler scheduler,
       FixtureMappingManager methodFixtureMappings)
    {
        if (cancellationTokenSource is null)
        {
            throw new ArgumentNullException(nameof(cancellationTokenSource));
        }

        return UITestCaseRunner.Run(
            this,
            UITestCase.GetAdapter(this.synchronizationContextType),
            this.settings,
            explicitOption,
            messageBus,
            constructorArguments,
            aggregator,
            cancellationTokenSource,
            parallelMode,
            scheduler,
            methodFixtureMappings);
    }

    protected override void Serialize(IXunitSerializationInfo info)
    {
        if (info is null)
        {
            throw new ArgumentNullException(nameof(info));
        }

        base.Serialize(info);
        info.AddValue(nameof(UISettingsAttribute.MaxAttempts), this.settings.MaxAttempts);
        info.AddValue(nameof(UISettingsAttribute.Culture), this.settings.Culture);
        info.AddValue(nameof(this.synchronizationContextType), this.synchronizationContextType);
    }

    protected override void Deserialize(IXunitSerializationInfo info)
    {
        if (info is null)
        {
            throw new ArgumentNullException(nameof(info));
        }

        base.Deserialize(info);
        this.settings = new()
        {
            MaxAttempts = info.GetValue<int>(nameof(UISettingsAttribute.MaxAttempts)),
            Culture = info.GetValue<string?>(nameof(UISettingsAttribute.Culture)),
        };
        this.synchronizationContextType = info.GetValue<UITestCase.SyncContextType>(nameof(this.synchronizationContextType));
    }
}
