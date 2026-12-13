// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;

// The parts of dotnet/runtime's TestUtilities (src/libraries/Common/tests/TestUtilities) that upstream library tests
// use, for the two lanes: desktop .NET 11 and NetWasm.

namespace Microsoft.DotNet.XUnitExtensions
{
    /// <summary>Thrown by a test to skip itself; the generated test records the row as skipped.</summary>
    public class SkipTestException : System.Exception
    {
        public SkipTestException(string reason) : base(reason) { }
    }
}

namespace Microsoft.DotNet.RemoteExecutor
{
    /// <summary>
    /// Upstream runs these tests in a child process. NetWasm can't start processes, and running them in the test process
    /// would let the state they change (culture, AppContext switches, static constructors) leak into other tests, so
    /// they skip in both lanes.
    /// </summary>
    public static class RemoteExecutor
    {
        public const int SuccessExitCode = 42;

        public static bool IsSupported => false;

        public static System.IDisposable Invoke(System.Action method) => throw Unsupported();
        public static System.IDisposable Invoke(System.Action<string> method, string arg) => throw Unsupported();
        public static System.IDisposable Invoke(System.Action<string, string> method, string arg1, string arg2) => throw Unsupported();
        public static System.IDisposable Invoke(System.Func<int> method) => throw Unsupported();
        public static System.IDisposable Invoke(System.Func<string, int> method, string arg) => throw Unsupported();
        public static System.IDisposable Invoke(System.Func<Task> method) => throw Unsupported();
        public static System.IDisposable Invoke(System.Func<string, Task> method, string arg) => throw Unsupported();
        public static System.IDisposable Invoke(System.Func<string, string, Task> method, string arg1, string arg2) => throw Unsupported();
        public static System.IDisposable Invoke(System.Func<string, string, string, Task> method, string arg1, string arg2, string arg3) => throw Unsupported();

        private static System.Exception Unsupported() => new Microsoft.DotNet.XUnitExtensions.SkipTestException("RemoteExecutor runs in a child process");
    }
}

namespace System
{
    /// <summary>The platform facts upstream tests branch on, as they are in each lane.</summary>
    public static partial class PlatformDetection
    {
        public static bool IsNetCore => true;
        public static bool IsNetFramework => false;
        public static bool IsNotNetFramework => true;
        public static bool IsBrowser => false;
        public static bool IsNotBrowser => true;
        public static bool IsWasi => Xunit.Upstream.UpstreamPlatform.IsNetWasm;
        public static bool IsNotWasi => !IsWasi;
        public static bool IsMobile => false;
        public static bool IsNotMobile => true;
        public static bool IsAndroid => false;
        public static bool IsNotArmProcess => true;
        public static bool IsBinaryFormatterSupported => false;
        public static bool IsNonZeroLowerBoundArraySupported => false;

        /// <summary>NetWasm runs one reactor with no preemptive threads.</summary>
        public static bool IsMultithreadingSupported => !Xunit.Upstream.UpstreamPlatform.IsNetWasm;

        public static bool IsThreadingSupported => IsMultithreadingSupported;

        /// <summary>
        /// Upstream compiles regular expressions and other code at run time when this is true; neither lane carries
        /// Roslyn at run time, so it is false in both.
        /// </summary>
        public static bool IsReflectionEmitSupported => false;

        public static bool IsNotBuiltWithAggressiveTrimming => true;

        /// <summary>The lanes don't run the tests that need several gigabytes of memory.</summary>
        public static bool Is64BitProcess => false;

        public static bool IsInvariantGlobalization { get; } = DetectInvariantGlobalization();

        public static bool IsNotInvariantGlobalization => !IsInvariantGlobalization;

        public static bool IsIcuGlobalization => IsNotInvariantGlobalization;

        private static bool DetectInvariantGlobalization()
        {
            try
            {
                return new CultureInfo("tr-TR").CompareInfo.Name.Length == 0 || CultureInfo.GetCultureInfo("tr-TR").Name.Length == 0;
            }
            catch (CultureNotFoundException)
            {
                return true;
            }
        }
    }

    /// <summary>
    /// Upstream's debugger-attribute checks read private members through reflection, which NetWasm doesn't carry;
    /// they skip in both lanes.
    /// </summary>
    public static class DebuggerAttributes
    {
        public static void ValidateDebuggerDisplayReferences(object obj) => throw Skipped();
        public static DebuggerAttributeInfo ValidateDebuggerTypeProxyProperties(object obj) => throw Skipped();
        public static object CreateDebuggerTypeProxyWithNullArgument(Type type) => throw Skipped();

        private static Exception Skipped() => new Microsoft.DotNet.XUnitExtensions.SkipTestException("debugger attributes are checked through private reflection");
    }

    public sealed class DebuggerAttributeInfo
    {
        public object Instance { get; } = new();
        public IEnumerable<PropertyInfo> Properties { get; } = Array.Empty<PropertyInfo>();
    }

    public static class AssertExtensions
    {
        public static T Throws<T>(string? expectedParamName, Action action) where T : ArgumentException
        {
            T exception = Xunit.Assert.Throws<T>(action);
            if (expectedParamName != exception.ParamName)
            {
                throw new Xunit.Sdk.XunitException($"ParamName: expected {expectedParamName ?? "null"}, actual {exception.ParamName ?? "null"}");
            }

            return exception;
        }

        public static T Throws<T>(string? expectedParamName, Func<object?> testCode) where T : ArgumentException =>
            Throws<T>(expectedParamName, () => { testCode(); });

        public static T Throws<T>(Action action) where T : Exception => Xunit.Assert.Throws<T>(action);

        public static T Throws<T>(string? netCoreParamName, string? netFxParamName, Action action) where T : ArgumentException =>
            Throws<T>(netCoreParamName, action);

        public static T Throws<T>(string? netCoreParamName, string? netFxParamName, Func<object?> testCode) where T : ArgumentException =>
            Throws<T>(netCoreParamName, testCode);

        public static void ThrowsAny<T1, T2>(Action action) where T1 : Exception where T2 : Exception
        {
            Exception? exception = Xunit.Record.Exception(action);
            if (exception is not T1 && exception is not T2)
            {
                throw new Xunit.Sdk.XunitException($"Expected {typeof(T1).Name} or {typeof(T2).Name}, actual {exception?.GetType().FullName ?? "no exception"}");
            }
        }
    }
}

namespace System.Globalization
{
    /// <summary>
    /// What the copied upstream files call for <c>new CultureInfo(name)</c> and <c>CultureInfo.GetCultureInfo(name)</c>
    /// (tools/NetWasm.UpstreamTests rewrites them). NetWasm's globalization is invariant, so a named culture can't be
    /// created; the invariant culture stands in, so data sources that list named cultures still give their other rows.
    /// Cases whose result depends on the named culture then differ, and the suite's manifest lists them.
    /// </summary>
    public static class UpstreamCulture
    {
        public static CultureInfo Get(string name)
        {
            try
            {
                return new CultureInfo(name);
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.InvariantCulture;
            }
        }

        public static CultureInfo Get(int culture)
        {
            try
            {
                return new CultureInfo(culture);
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.InvariantCulture;
            }
        }
    }
}
