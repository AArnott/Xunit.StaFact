// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the Ms-PL license. See LICENSE file in the project root for full license information.

namespace Xunit;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class UISettingsAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the cultures under which to execute a test.
    /// </summary>
    /// <value>
    /// <para>Leave unset to inherit the value from an attribute applied to a containing type.</para>
    /// <para>Set one or more valid culture names to execute the test once for each culture.</para>
    /// </value>
    public string[]? Cultures { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of retry attempts for a test.
    /// </summary>
    /// <value>
    /// <list type="bullet">
    /// <item><description>Leave unset to inherit the value from an attribute applied to a containing type (the ultimate default being <c>1</c>)</description></item>
    /// <item><description><c>1</c> to not retry the test on failure</description></item>
    /// <item><description>An explicit value greater than <c>1</c> to retry the test up to a total of this many attempts on failure</description></item>
    /// </list>
    /// </value>
    public int MaxAttempts { get; set; }

    /// <summary>
    /// Gets or sets the culture selected for one discovered test case.
    /// </summary>
    /// <remarks>
    /// This value is populated from <see cref="Cultures"/> during discovery and is serialized with the test case.
    /// </remarks>
    internal string? Culture { get; set; }

    /// <summary>
    /// Creates a settings instance with the ultimate default values.
    /// </summary>
    /// <returns>A new settings instance with <see cref="MaxAttempts"/> set to 1.</returns>
    /// <remarks>
    /// This is a factory rather than a cached singleton because callers mutate the returned instance.
    /// </remarks>
    internal static UISettingsAttribute CreateDefault() => new() { MaxAttempts = 1 };

    /// <summary>
    /// Applies traits to a test case based on the settings in this attribute.
    /// </summary>
    /// <param name="testCase">The test case to add traits to.</param>
    internal void ApplyTraits(XunitTestCase testCase)
    {
        if (this.MaxAttempts > 1)
        {
            if (!testCase.Traits.ContainsKey("MaxAttempts"))
            {
                testCase.Traits.Add("MaxAttempts", new() { this.MaxAttempts.ToString() });
            }
        }

        if (this.Culture is not null)
        {
            if (!testCase.Traits.ContainsKey("Culture"))
            {
                testCase.Traits.Add("Culture", new() { this.Culture });
            }
        }
    }
}
