// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// The part of xUnit's API that dotnet/runtime's library tests use, so their files compile unchanged into a NetWasm TUnit
// suite. xUnit itself can't run there: its runner discovers tests with reflection, and its assertion library inspects
// values with reflection too (Assert.Equal on two arrays fails in its CollectionTracker). The attributes are only
// markers that tools/NetWasm.UpstreamTests reads; the assertions are written without reflection.
namespace Xunit
{
    [AttributeUsage(AttributeTargets.Method)]
    public class FactAttribute : Attribute
    {
        public string? Skip { get; set; }
        public int Timeout { get; set; }
        public string? DisplayName { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public class TheoryAttribute : FactAttribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class InlineDataAttribute : Attribute
    {
        public InlineDataAttribute(params object?[]? data) { }
        public string? Skip { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MemberDataAttribute : Attribute
    {
        public MemberDataAttribute(string memberName, params object?[]? parameters) { }
        public Type? MemberType { get; set; }
        public string? Skip { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ConditionalFactAttribute : FactAttribute
    {
        public ConditionalFactAttribute(params string[] conditions) { }
        public ConditionalFactAttribute(Type calleeType, params string[] conditions) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ConditionalTheoryAttribute : TheoryAttribute
    {
        public ConditionalTheoryAttribute(params string[] conditions) { }
        public ConditionalTheoryAttribute(Type calleeType, params string[] conditions) { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class ActiveIssueAttribute : Attribute
    {
        public ActiveIssueAttribute(string issue) { }
        public ActiveIssueAttribute(string issue, TestPlatforms platforms) { }
        public ActiveIssueAttribute(string issue, TestRuntimes runtimes) { }
        public ActiveIssueAttribute(string issue, TargetFrameworkMonikers frameworks) { }
    }

    [AttributeUsage(AttributeTargets.All)]
    public sealed class OuterLoopAttribute : Attribute
    {
        public OuterLoopAttribute() { }
        public OuterLoopAttribute(string reason) { }
        public OuterLoopAttribute(string reason, TestPlatforms platforms) { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class SkipOnTargetFrameworkAttribute : Attribute
    {
        public SkipOnTargetFrameworkAttribute(TargetFrameworkMonikers frameworks, string? reason = null) { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class SkipOnCoreClrAttribute : Attribute
    {
        public SkipOnCoreClrAttribute(string reason) { }
        public SkipOnCoreClrAttribute(string reason, RuntimeConfiguration configurations) { }
        public SkipOnCoreClrAttribute(string reason, RuntimeTestModes modes) { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class PlatformSpecificAttribute : Attribute
    {
        public PlatformSpecificAttribute(TestPlatforms platforms) { }
    }

    [Flags]
    public enum TestPlatforms
    {
        Windows = 1, Linux = 2, OSX = 4, FreeBSD = 8, NetBSD = 16, illumos = 32, Solaris = 64, iOS = 128, tvOS = 256,
        Android = 512, Browser = 1024, MacCatalyst = 2048, LinuxBionic = 4096, Wasi = 8192, Haiku = 16384,
        AnyUnix = FreeBSD | Linux | NetBSD | OSX | illumos | Solaris | iOS | tvOS | MacCatalyst | Android | Browser | LinuxBionic | Wasi | Haiku,
        Any = ~0,
    }

    [Flags]
    public enum TargetFrameworkMonikers { Netcoreapp = 1, NetFramework = 2, Any = ~0 }

    [Flags]
    public enum TestRuntimes { CoreCLR = 1, Mono = 2, Any = ~0 }

    [Flags]
    public enum RuntimeConfiguration { Any = ~0, Checked = 1, Debug = 2, Release = 4 }

    [Flags]
    public enum RuntimeTestModes
    {
        Any = 0, RegularRun = 1, JitStress = 2, JitStressRegs = 4, JitMinOpts = 8, TailcallStress = 16, ZapDisable = 32,
        GCStress3 = 64, GCStressC = 128, AnyGCStress = GCStress3 | GCStressC,
        JitStressGroup = JitStress | JitStressRegs | JitMinOpts | TailcallStress,
    }

    public class TheoryData : IEnumerable<object?[]>
    {
        private readonly List<object?[]> _rows = new();
        protected void AddRow(params object?[] values) => _rows.Add(values);
        public IEnumerator<object?[]> GetEnumerator() => _rows.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public class TheoryData<T1> : TheoryData { public void Add(T1 p1) => AddRow(p1); }
    public class TheoryData<T1, T2> : TheoryData { public void Add(T1 p1, T2 p2) => AddRow(p1, p2); }
    public class TheoryData<T1, T2, T3> : TheoryData { public void Add(T1 p1, T2 p2, T3 p3) => AddRow(p1, p2, p3); }
    public class TheoryData<T1, T2, T3, T4> : TheoryData { public void Add(T1 p1, T2 p2, T3 p3, T4 p4) => AddRow(p1, p2, p3, p4); }
    public class TheoryData<T1, T2, T3, T4, T5> : TheoryData { public void Add(T1 p1, T2 p2, T3 p3, T4 p4, T5 p5) => AddRow(p1, p2, p3, p4, p5); }

    public static class Record
    {
        public static Exception? Exception(Action testCode)
        {
            try { testCode(); return null; }
            catch (Exception exception) { return exception; }
        }

        public static Exception? Exception(Func<object?> testCode)
        {
            try { testCode(); return null; }
            catch (Exception exception) { return exception; }
        }
    }

    /// <summary>xUnit's assertions that upstream's library tests use, compared the way xUnit compares.</summary>
    public static class Assert
    {
        [DoesNotReturn]
        public static void Fail(string message) => throw new Sdk.XunitException(message);

        public static void True([DoesNotReturnIf(false)] bool condition, string? userMessage = null) { if (!condition) Fail("Assert.True() Failure " + userMessage); }
        public static void True([DoesNotReturnIf(false)] bool? condition, string? userMessage = null) { if (condition != true) Fail("Assert.True() Failure " + userMessage); }
        public static void False([DoesNotReturnIf(true)] bool condition, string? userMessage = null) { if (condition) Fail("Assert.False() Failure " + userMessage); }
        public static void False([DoesNotReturnIf(true)] bool? condition, string? userMessage = null) { if (condition != false) Fail("Assert.False() Failure " + userMessage); }
        public static void Null(object? value) { if (value is not null) Fail("Assert.Null() Failure: " + Show(value)); }
        public static void NotNull([NotNull] object? value) { if (value is null) Fail("Assert.NotNull() Failure"); }
        public static void Same(object? expected, object? actual) { if (!ReferenceEquals(expected, actual)) Fail($"Assert.Same() Failure: {Show(expected)} vs {Show(actual)}"); }
        public static void NotSame(object? expected, object? actual) { if (ReferenceEquals(expected, actual)) Fail("Assert.NotSame() Failure"); }

        public static void Equal(string? expected, string? actual) => Equal(expected, actual, ignoreCase: false);

        public static void Equal(string? expected, string? actual, bool ignoreCase = false, bool ignoreLineEndingDifferences = false, bool ignoreWhiteSpaceDifferences = false)
        {
            if (ignoreLineEndingDifferences)
            {
                expected = expected?.Replace("\r\n", "\n").Replace('\r', '\n');
                actual = actual?.Replace("\r\n", "\n").Replace('\r', '\n');
            }

            if (!string.Equals(expected, actual, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                Fail($"Assert.Equal() Failure: expected {Show(expected)}, actual {Show(actual)}");
            }
        }

        public static void Equal(double expected, double actual, int precision)
        {
            if (Math.Round(expected, precision) != Math.Round(actual, precision))
            {
                Fail($"Assert.Equal() Failure: expected {expected}, actual {actual} (precision {precision})");
            }
        }

        public static void Equal<T>(T expected, T actual)
        {
            if (expected is IEnumerable expectedItems && actual is IEnumerable actualItems && expected is not string)
            {
                SequenceEqual(expectedItems, actualItems);
            }
            else if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                Fail($"Assert.Equal() Failure: expected {Show(expected)}, actual {Show(actual)}");
            }
        }

        public static void Equal<T>(IEnumerable<T>? expected, IEnumerable<T>? actual) => SequenceEqual(expected, actual);

        public static void Equal<T>(T[]? expected, T[]? actual) => SequenceEqual(expected, actual);

        public static void Equal<T>(T expected, T actual, IEqualityComparer<T> comparer)
        {
            if (!comparer.Equals(expected, actual))
            {
                Fail($"Assert.Equal() Failure: expected {Show(expected)}, actual {Show(actual)}");
            }
        }

        public static void NotEqual<T>(T expected, T actual)
        {
            if (EqualityComparer<T>.Default.Equals(expected, actual))
            {
                Fail($"Assert.NotEqual() Failure: {Show(actual)}");
            }
        }

        public static T Throws<T>(Action testCode) where T : Exception => Check<T>(Record.Exception(testCode), exact: true);
        public static T Throws<T>(Func<object?> testCode) where T : Exception => Check<T>(Record.Exception(testCode), exact: true);
        public static T ThrowsAny<T>(Action testCode) where T : Exception => Check<T>(Record.Exception(testCode), exact: false);
        public static T ThrowsAny<T>(Func<object?> testCode) where T : Exception => Check<T>(Record.Exception(testCode), exact: false);
        public static async Task<T> ThrowsAsync<T>(Func<Task> testCode) where T : Exception => Check<T>(await RecordAsync(testCode), exact: true);
        public static async Task<T> ThrowsAnyAsync<T>(Func<Task> testCode) where T : Exception => Check<T>(await RecordAsync(testCode), exact: false);

        public static T IsType<T>([NotNull] object? value)
        {
            if (value is null || value.GetType() != typeof(T))
            {
                Fail($"Assert.IsType() Failure: expected {typeof(T).FullName}, actual {value?.GetType().FullName ?? "null"}");
            }

            return (T)value!;
        }

        public static T IsAssignableFrom<T>([NotNull] object? value)
        {
            if (value is not T typed)
            {
                Fail($"Assert.IsAssignableFrom() Failure: expected {typeof(T).FullName}, actual {value?.GetType().FullName ?? "null"}");
                throw null!;
            }

            return typed;
        }

        public static void Empty(IEnumerable collection) { if (collection.Cast<object?>().Any()) Fail("Assert.Empty() Failure"); }
        public static void NotEmpty(IEnumerable collection) { if (!collection.Cast<object?>().Any()) Fail("Assert.NotEmpty() Failure"); }

        public static T Single<T>(IEnumerable<T> collection)
        {
            var items = collection.ToList();
            if (items.Count != 1)
            {
                Fail($"Assert.Single() Failure: {items.Count} items");
            }

            return items[0];
        }

        public static object? Single(IEnumerable collection) => Single(collection.Cast<object?>());

        public static void All<T>(IEnumerable<T> collection, Action<T> action) { foreach (T item in collection) action(item); }

        public static void Collection<T>(IEnumerable<T> collection, params Action<T>[] inspectors)
        {
            var items = collection.ToList();
            if (items.Count != inspectors.Length)
            {
                Fail($"Assert.Collection() Failure: {items.Count} items, {inspectors.Length} inspectors");
            }

            for (int i = 0; i < items.Count; i++)
            {
                inspectors[i](items[i]);
            }
        }

        public static void Contains<T>(T expected, IEnumerable<T> collection) { if (!collection.Contains(expected)) Fail($"Assert.Contains() Failure: {Show(expected)} not found"); }
        public static void Contains<T>(IEnumerable<T> collection, Predicate<T> filter) { if (!collection.Any(item => filter(item))) Fail("Assert.Contains() Failure: no item matched"); }
        public static void Contains(string expectedSubstring, string? actualString) => Contains(expectedSubstring, actualString, StringComparison.Ordinal);
        public static void Contains(string expectedSubstring, string? actualString, StringComparison comparisonType) { if (actualString is null || !actualString.Contains(expectedSubstring, comparisonType)) Fail($"Assert.Contains() Failure: {Show(expectedSubstring)} not in {Show(actualString)}"); }
        public static void DoesNotContain<T>(T expected, IEnumerable<T> collection) { if (collection.Contains(expected)) Fail($"Assert.DoesNotContain() Failure: {Show(expected)} found"); }
        public static void DoesNotContain(string expectedSubstring, string? actualString) { if (actualString is not null && actualString.Contains(expectedSubstring, StringComparison.Ordinal)) Fail($"Assert.DoesNotContain() Failure: {Show(expectedSubstring)} in {Show(actualString)}"); }
        public static void StartsWith(string? expectedStartString, string? actualString) => StartsWith(expectedStartString, actualString, StringComparison.CurrentCulture);
        public static void StartsWith(string? expectedStartString, string? actualString, StringComparison comparisonType) { if (expectedStartString is null || actualString is null || !actualString.StartsWith(expectedStartString, comparisonType)) Fail($"Assert.StartsWith() Failure: {Show(actualString)} does not start with {Show(expectedStartString)}"); }
        public static void EndsWith(string? expectedEndString, string? actualString) { if (expectedEndString is null || actualString is null || !actualString.EndsWith(expectedEndString, StringComparison.CurrentCulture)) Fail($"Assert.EndsWith() Failure: {Show(actualString)} does not end with {Show(expectedEndString)}"); }
        public static void InRange<T>(T actual, T low, T high) where T : IComparable { if (actual.CompareTo(low) < 0 || actual.CompareTo(high) > 0) Fail($"Assert.InRange() Failure: {actual} is not in [{low}, {high}]"); }
        public static void Matches(string expectedRegexPattern, string? actualString) { if (actualString is null || !Regex.IsMatch(actualString, expectedRegexPattern)) Fail($"Assert.Matches() Failure: {Show(actualString)}"); }
        public static void Matches(Regex expectedRegex, string? actualString) { if (actualString is null || !expectedRegex.IsMatch(actualString)) Fail($"Assert.Matches() Failure: {Show(actualString)}"); }
        public static void DoesNotMatch(string expectedRegexPattern, string? actualString) { if (actualString is not null && Regex.IsMatch(actualString, expectedRegexPattern)) Fail($"Assert.DoesNotMatch() Failure: {Show(actualString)}"); }
        public static void DoesNotMatch(Regex expectedRegex, string? actualString) { if (actualString is not null && expectedRegex.IsMatch(actualString)) Fail($"Assert.DoesNotMatch() Failure: {Show(actualString)}"); }

        private static async Task<Exception?> RecordAsync(Func<Task> testCode)
        {
            try { await testCode(); return null; }
            catch (Exception exception) { return exception; }
        }

        private static T Check<T>(Exception? exception, bool exact) where T : Exception
        {
            // A test-utility stub that skips (RemoteExecutor, DebuggerAttributes) skips the test, whatever it was expected to throw.
            if (exception is Microsoft.DotNet.XUnitExtensions.SkipTestException skip && skip is not T)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(skip);
            }

            if (exception is null)
            {
                Fail($"Assert.Throws() Failure: no exception was thrown, expected {typeof(T).FullName}");
            }

            if (exact ? exception!.GetType() != typeof(T) : exception is not T)
            {
                Fail($"Assert.Throws() Failure: expected {typeof(T).FullName}, actual {exception!.GetType().FullName}: {exception.Message}");
            }

            return (T)exception!;
        }

        private static void SequenceEqual(IEnumerable? expected, IEnumerable? actual)
        {
            if (expected is null || actual is null)
            {
                if (!ReferenceEquals(expected, actual))
                {
                    Fail($"Assert.Equal() Failure: expected {Show(expected)}, actual {Show(actual)}");
                }

                return;
            }

            var expectedItems = expected.Cast<object?>().ToList();
            var actualItems = actual.Cast<object?>().ToList();
            if (expectedItems.Count != actualItems.Count)
            {
                Fail($"Assert.Equal() Failure: expected {expectedItems.Count} items, actual {actualItems.Count}");
            }

            for (int i = 0; i < expectedItems.Count; i++)
            {
                if (expectedItems[i] is IEnumerable expectedItem && actualItems[i] is IEnumerable actualItem && expectedItems[i] is not string)
                {
                    SequenceEqual(expectedItem, actualItem);
                }
                else if (!Equals(expectedItems[i], actualItems[i]))
                {
                    Fail($"Assert.Equal() Failure at [{i}]: expected {Show(expectedItems[i])}, actual {Show(actualItems[i])}");
                }
            }
        }

        private static string Show(object? value) => value switch
        {
            null => "null",
            string text => "\"" + text + "\"",
            _ => value.ToString() ?? "",
        };
    }
}

namespace Xunit.Sdk
{
    public class XunitException : Exception
    {
        public XunitException() { }
        public XunitException(string? userMessage) : base(userMessage) { }
    }
}
