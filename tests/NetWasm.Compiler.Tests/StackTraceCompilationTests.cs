// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using Xunit;

namespace NetWasm.Compiler.Tests;

public sealed class StackTraceCompilationTests
{
    private const string Source = """
        using System;
        using System.Diagnostics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private delegate void Thrower();

            public static int Run(int enabled)
            {
                if (enabled == 0)
                {
                    try { ThrowLeaf(); }
                    catch (Exception error)
                    {
                        return error.StackTrace is null ? 0 : -1;
                    }
                }

                if (enabled == 2)
                {
                    var error = Capture(ThrowImplicitly);
                    return error is null
                        ? -20
                        : HasStackTrace(error) ? 0 : -21;
                }

                if (enabled == 4)
                {
                    // A trace starts at the method whose check failed, or that
                    // called a StackTraceHidden helper, as on desktop.
                    var implicitTrace = Capture(ThrowImplicitly).StackTrace;
                    var helperTrace = Capture(CallsHiddenHelper).StackTrace;
                    var typeTrace = Capture(CallsHiddenType).StackTrace;
                    return implicitTrace is null || helperTrace is null || typeTrace is null ? -40
                        : !FirstFrame(implicitTrace).Contains("ThrowImplicitly") || implicitTrace.Contains("RuntimeExceptionHelpers") ? -41
                        : !FirstFrame(helperTrace).Contains("CallsHiddenHelper") || helperTrace.Contains("HiddenHelper.") ? -42
                        : !FirstFrame(typeTrace).Contains("CallsHiddenType") || typeTrace.Contains("HiddenType.Fail") || typeTrace.Contains("HiddenType.Throw") ? -43
                        : 0;
                }

                if (enabled == 3)
                {
                    var error = Capture(ThrowLeaf);
                    // Without its method-symbols sidecar a frame reads as its ID (issue 225).
                    return error.StackTrace is not null &&
                        error.StackTrace.Contains("method#") &&
                        !error.StackTrace.Contains("ThrowLeaf") ? 0 : -30;
                }

                var nested = Capture(() => Generic<int>.Throw());
                if (nested.StackTrace is null ||
                    !nested.StackTrace.Contains("ThrowLeaf") ||
                    CountFrames(nested.StackTrace) < 4)
                {
                    return -2;
                }

                var constructed = Capture(() => new ThrowingType());
                if (constructed.StackTrace is null ||
                    CountFrames(constructed.StackTrace) < 3)
                {
                    return -3;
                }

                var implicitFailure = Capture(ThrowImplicitly);
                if (implicitFailure is null)
                {
                    return -40;
                }
                if (implicitFailure.StackTrace is null)
                {
                    return -4;
                }

                var preserved = CaptureRethrow();
                var recaptured = CaptureThrowException();
                if (preserved.StackTrace is null || recaptured.StackTrace is null ||
                    CountFrames(preserved.StackTrace) <= CountFrames(recaptured.StackTrace))
                {
                    return -5;
                }

                var finallyRan = false;
                try
                {
                    ThrowLeaf();
                }
                catch (Exception error) when (error.StackTrace is not null)
                {
                }
                finally
                {
                    finallyRan = true;
                }
                return finallyRan ? 0 : -6;
            }

            private static Exception Capture(Thrower thrower)
            {
                try { thrower(); }
                catch (Exception error) { return error; }
                throw new Exception("unreachable");
            }

            private static Exception CaptureRethrow()
            {
                try { ThrowLeaf(); }
                catch
                {
                    try { throw; }
                    catch (Exception error) { return error; }
                }
                throw new Exception("unreachable");
            }

            private static Exception CaptureThrowException()
            {
                try { ThrowLeaf(); }
                catch (Exception error)
                {
                    try { throw error; }
                    catch (Exception recaptured) { return recaptured; }
                }
                throw new Exception("unreachable");
            }

            private static int CountFrames(string trace)
            {
                var count = 1;
                for (var index = 0; index < trace.Length; index++)
                {
                    if (trace[index] == '\n') { count++; }
                }
                return count;
            }

            private static string FirstFrame(string trace) =>
                trace.Split('\n')[0];

            // The methods a trace must start at are frames of their own: an optimized build inlines a small callee into
            // its caller, as desktop's JIT does, and a known-argument copy of Capture calls the method it is passed
            // directly.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void CallsHiddenHelper() => HiddenHelper.Fail();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void CallsHiddenType() => HiddenType.Fail();

            private static class HiddenHelper
            {
                [StackTraceHidden]
                public static void Fail() => throw new InvalidOperationException();
            }

            [StackTraceHidden]
            private static class HiddenType
            {
                public static void Fail() => Throw();

                private static void Throw() => throw new InvalidOperationException();
            }

            private static bool HasStackTrace(Exception error) =>
                error is not null && error.StackTrace is not null;

            private static void ThrowLeaf() => throw new Exception("leaf");

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ThrowImplicitly()
            {
                int[] values = null!;
                _ = values.Length;
            }

            private sealed class ThrowingType
            {
                public ThrowingType() => ThrowLeaf();
            }

            private static class Generic<T>
            {
                public static void Throw() => ThrowLeaf();
            }
        }
        """;

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void InstrumentedBuildCapturesManagedFrames(
        bool optimize,
        WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var result = executor.Execute(new CompilationScenario(
            "StackTraceEnabled",
            Source,
            "EntryPoint",
            optimize,
            target,
            1,
            [])
        {
            EmitStackTrace = true,
            // The program counts the frames a throw leaves behind, which a level that inlines the leaf changes, as
            // desktop's optimized build does.
            Optimization = FinalWasmOptimization.Oz,
        });

        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void DisabledBuildLeavesStackTraceNull(
        bool optimize,
        WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var result = executor.Execute(new CompilationScenario(
            "StackTraceDisabled",
            Source,
            "EntryPoint",
            optimize,
            target,
            0,
            []));

        Assert.Equal(0, result);
    }

    [Fact]
    public void InstrumentedBuildCapturesImplicitExceptionFrame()
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var result = executor.Execute(new CompilationScenario(
            "StackTraceImplicit",
            Source,
            "EntryPoint",
            false,
            WasmTarget.Wasm32,
            2,
            [])
        {
            EmitStackTrace = true,
        });

        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void InstrumentedBuildHidesThrowHelperFrames(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var result = executor.Execute(new CompilationScenario(
            "StackTraceHidden",
            Source,
            "EntryPoint",
            optimize,
            target,
            4,
            [])
        {
            EmitStackTrace = true,
        });

        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void InstrumentedBuildReadsMethodIdsWithoutItsSidecar(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var result = executor.Execute(new CompilationScenario(
            "StackTraceFallback",
            Source,
            "EntryPoint",
            false,
            target,
            3,
            [])
        {
            EmitStackTrace = true,
            LoadStackTraceSymbols = false,
        });

        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    [Trait("Issue", "64")]
    public void PortablePdbDistinguishesLocationsWithinOneMethod(
        bool optimize,
        WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        const string source = """
            using System;

            public static class EntryPoint
            {
                public static int Run(int location)
                {
                    try { ThrowAt(location); }
                    catch (Exception error)
                    {
                        var expected = location == 1 ? 101 : 202;
                        return error.StackTrace is not null &&
                            error.StackTrace.Contains("TraceFixture.cs:line " + expected)
                            ? 0
                            : -1;
                    }
                    return -2;
                }

                private static void ThrowAt(int location)
                {
                    if (location == 1)
                    {
            #line 101 "Safe/TraceFixture.cs"
                        throw new InvalidOperationException("first");
            #line default
                    }
            #line 202 "Safe/TraceFixture.cs"
                    throw new InvalidOperationException("second");
            #line default
                }
            }
            """;

        foreach (var location in new[] { 1, 2 })
        {
            var result = executor.Execute(new CompilationScenario(
                $"SourceLine{location}{optimize}{target}",
                source,
                "EntryPoint",
                optimize,
                target,
                location,
                [])
            {
                EmitPortablePdb = true,
                EmitStackTrace = true,
            });

            Assert.Equal(0, result);
        }
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    [Trait("Issue", "64")]
    public void AsyncTaskDispatchPreservesOriginalSourceLocation(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        const string source = """
            using System;
            using System.Threading.Tasks;
            using System.Threading.Tasks.Sources;

            public sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;
                public ValueTask<int> Task => new(this, _core.Version);
                public void Complete(int value) => _core.SetResult(value);
                public int GetResult(short token) => _core.GetResult(token);
                public ValueTaskSourceStatus GetStatus(short token) => _core.GetStatus(token);
                public void OnCompleted(Action<object?> continuation, object? state,
                    short token, ValueTaskSourceOnCompletedFlags flags) =>
                    _core.OnCompleted(continuation, state, token, flags);
            }

            public static class EntryPoint
            {
                private static Task<int>? _pending;

                public static int Run(int input)
                {
                    var source = new Source();
                    _pending = FailAfter<int>(source.Task);
                    source.Complete(input);
                    return 0;
                }

                public static int Observe()
                {
                    try { return _pending!.GetAwaiter().GetResult(); }
                    catch (InvalidOperationException error)
                    {
                        return error.StackTrace is not null &&
                            error.StackTrace.Contains("AsyncTrace.cs:line 303")
                            ? 0
                            : -1;
                    }
                }

                private static async Task<int> FailAfter<T>(ValueTask<int> gate)
                {
                    await gate;
            #line 303 "Safe/AsyncTrace.cs"
                    throw new InvalidOperationException("async failure");
            #line default
                }
            }
            """;

        var result = executor.Execute(new CompilationScenario(
            $"AsyncSourceLine{target}",
            source,
            "EntryPoint",
            false,
            target,
            1,
            [])
        {
            EmitPortablePdb = true,
            EmitStackTrace = true,
            ObserveMethodName = "Observe",
            WitPath = Path.Combine(
                assets.Root,
                "wit",
                "netwasm-platform-1.0.0"),
            WitWorld = "netwasm:platform/platform@1.0.0",
        });

        Assert.Equal(0, result);
    }

    // Levels differ here as desktop's Debug and Release builds do (optimization.md, "When levels behave differently"):
    // O0 inlines only AggressiveInlining methods, O3 also a small callee, and an inlined method runs in its caller's
    // frame, so a trace it captures leaves it out. The result's bits: Here has a frame, HereInlined has a frame.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, 1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, 0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, 1, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O3, 0, WasmTarget.Wasm64)]
    public void AnInlinedMethodHasNoFrameOfItsOwn(FinalWasmOptimization optimization, int frames, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        const string source = """
            using System.Diagnostics;
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var trace = Outer();
                    return (trace.Contains("EntryPoint::Here\n") || trace.EndsWith("EntryPoint::Here") ? 1 : 0) |
                        (trace.Contains("EntryPoint::HereInlined") ? 2 : 0);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static string Outer() => Here() + HereInlined();

                private static string Here() => new StackTrace().ToString();

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static string HereInlined() => new StackTrace().ToString();
            }
            """;

        var result = executor.Execute(new CompilationScenario("InlinedFrames", source, "EntryPoint", true, target, 0, [])
        {
            EmitStackTrace = true,
            Optimization = optimization,
        });

        Assert.Equal(frames, result);
    }

    // Eight levels of a small recursion: O3 inlines it into itself twice, so every third level has a frame, and the first
    // three are in Run's. NoInlining keeps every level.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, false, 8, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, false, 2, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, true, 8, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, false, 8, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, false, 8, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O3, false, 2, WasmTarget.Wasm64)]
    public void AMethodInlinedIntoItselfHasAFrameForEveryThirdLevel(
        FinalWasmOptimization optimization, bool noInlining, int frames, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var source = $$"""
            using System;
            using System.Diagnostics;
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                public static int Run(int input) => Levels(7) - 7;

                {{(noInlining ? "[MethodImpl(MethodImplOptions.NoInlining)]" : "")}}
                private static int Levels(int n) => n == 0 ? Frames() : Levels(n - 1) + 1;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Frames() => new StackTrace().ToString().Split("EntryPoint::Levels").Length - 1;
            }
            """;

        var result = executor.Execute(new CompilationScenario("RecursiveFrames", source, "EntryPoint", true, target, 0, [])
        {
            EmitStackTrace = true,
            Optimization = optimization,
        });

        Assert.Equal(frames, result);
    }

    // A throw at each of three levels. The level that throws has a frame with the throw's line, unless it is an inlined
    // copy: then the trace starts at the level above, with the line of its call, as for every inlined method. The levels
    // above show the line of their call.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, 111)]
    [InlineData(FinalWasmOptimization.O3, 122)]
    public void ATraceOfAMethodInlinedIntoItselfShowsTheLinesOfItsFrames(FinalWasmOptimization optimization, int expected)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        const string source = """
            using System;

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var lines = 0;
                    for (var level = 0; level < 3; level++)
                    {
                        try { Levels(9, level); }
                        catch (InvalidOperationException error)
                        {
                            var trace = error.StackTrace!.Split('\n');
                            var thrown = trace[0].Contains("EntryPoint::Levels in Safe/Recursion.cs:line 101") ? 1
                                : trace[0].Contains("EntryPoint::Levels in Safe/Recursion.cs:line 202") ? 2 : 3;
                            var called = trace[1].Contains("EntryPoint::Levels in Safe/Recursion.cs:line 202");
                            lines = lines * 10 + (called ? thrown : 4);
                        }
                    }
                    return lines;
                }

                private static int Levels(int n, int level)
                {
                    if (n == level)
            #line 101 "Safe/Recursion.cs"
                        throw new InvalidOperationException();
            #line 202 "Safe/Recursion.cs"
                    return Levels(n - 1, level) + 1;
            #line default
                }
            }
            """;

        var result = executor.Execute(
            new CompilationScenario("RecursiveThrow", source, "EntryPoint", true, WasmTarget.Wasm32, 0, [])
            {
                EmitPortablePdb = true,
                EmitStackTrace = true,
                Optimization = optimization,
            });

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Trait("Issue", "64")]
    public void PreservedDispatchCapturesFreshException(int mode)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        const string source = """
            using System;
            using System.Runtime.ExceptionServices;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                public static int Run(int mode)
                {
                    try
                    {
                        var error = new InvalidOperationException("fresh");
                        if (mode == 1)
                        {
                            ExceptionDispatchInfo.Throw(error);
                        }
                        return Task.FromException<int>(error).GetAwaiter().GetResult();
                    }
                    catch (InvalidOperationException error)
                    {
                        return error.StackTrace is not null &&
                            error.StackTrace.Contains("EntryPoint::Run") ? 0 : -1;
                    }
                    return -2;
                }
            }
            """;

        var result = executor.Execute(new CompilationScenario(
            $"FreshPreservedDispatch{mode}",
            source,
            "EntryPoint",
            false,
            WasmTarget.Wasm32,
            mode,
            [])
        {
            EmitStackTrace = true,
            WitPath = Path.Combine(
                assets.Root,
                "wit",
                "netwasm-platform-1.0.0"),
            WitWorld = "netwasm:platform/platform@1.0.0",
            Exports =
            [
                new RequestedExport("run", "EntryPoint", "Run"),
            ],
        });

        Assert.Equal(0, result);
    }

    [Fact]
    [Trait("Issue", "64")]
    public void ConstructedGenericMethodUsesDefinitionSourceLocations()
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        const string source = """
            using System;

            public static class EntryPoint
            {
                public static int Run(int value)
                {
                    try { Generic<int>.Throw(value); }
                    catch (InvalidOperationException error)
                    {
                        return error.StackTrace is not null &&
                            error.StackTrace.Contains("GenericTrace.cs:line 77") ? 0 : -1;
                    }
                    return -2;
                }

                private static class Generic<T>
                {
                    public static void Throw(T value)
                    {
            #line 77 "Safe/GenericTrace.cs"
                        throw new InvalidOperationException(value!.ToString());
            #line default
                    }
                }
            }
            """;

        var result = executor.Execute(new CompilationScenario(
            "ConstructedGenericSourceLine",
            source,
            "EntryPoint",
            false,
            WasmTarget.Wasm32,
            1,
            [])
        {
            EmitPortablePdb = true,
            EmitStackTrace = true,
        });

        Assert.Equal(0, result);
    }

    // A generic frame reads as any other, by its definition's type and method, as on desktop: what the compiler calls an
    // instance (its assembly, arguments and token) is in no trace, also not in one of an exception nothing catches.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void GenericFramesAreNamedByTheirDefinition(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        const string source = """
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                private static string traces = "";

                public static int Run(int value)
                {
                    Capture(static () => new Box<Dto>().Read());
                    Capture(static () => new Box<int>().Read());
                    Capture(static () => new Box<Dto>().Map<string>());
                    Capture(static () => _ = new Box<Dto>().Item);
                    Capture(static () => ((IReader<Dto>)new Box<Dto>()).ReadAs());
                    Capture(static () => new Box<Dto>.Inner<int>().Read());
                    Capture(static () => new Cell<Dto>().Read());
                    Capture(static () => new Made<Dto>());
                    Capture(static () => Started<Dto>.Touch());
                    Capture(static () => Tools.Convert<Dto, string>());
                    Capture(static () => Tools.Lambda<Dto>());
                    Capture(static () => Tools.Local<Dto>());
                    Capture(static () => { foreach (var item in Tools.Iterate<Dto>()) { } });
                    Capture(static () => Tools.WaitAsync<Dto>().GetAwaiter().GetResult());
                    Tools.Unhandled<Dto>(traces);
                    return 0;
                }

                private static void Capture(Action action)
                {
                    try { action(); }
                    catch (Exception error) { traces += (error.InnerException ?? error).StackTrace + "\n"; }
                }
            }

            public sealed class Dto { }

            public interface IReader<T> { T ReadAs(); }

            public class Box<T> : IReader<T>
            {
                public T Item => throw new InvalidOperationException();
                T IReader<T>.ReadAs() => throw new InvalidOperationException();
                public TOther Map<TOther>() => throw new InvalidOperationException();
                public T Read()
                {
            #line 77 "Safe/GenericNames.cs"
                    throw new InvalidOperationException();
            #line default
                }

                public sealed class Inner<TInner> { public T Read() => throw new InvalidOperationException(); }
            }

            public struct Cell<T> { public T Read() => throw new InvalidOperationException(); }

            public sealed class Made<T> { public Made() => throw new InvalidOperationException(); }

            public static class Started<T>
            {
                private static readonly int value;
                static Started() { value = 1; throw new InvalidOperationException(); }
                public static void Touch() { if (value == 0) throw new NotSupportedException(); }
            }

            public static class Tools
            {
                public static TOut Convert<TIn, TOut>() => throw new InvalidOperationException();
                public static void Lambda<T>() { Action<T[]> thrower = static items => throw new InvalidOperationException(); thrower(null!); }
                public static void Local<T>() { Thrower(); static T Thrower() => throw new InvalidOperationException(); }
                public static IEnumerable<T> Iterate<T>() { yield return default!; throw new InvalidOperationException(); }
                public static async Task<T> WaitAsync<T>() { await Task.CompletedTask; throw new InvalidOperationException(); }
                public static void Unhandled<T>(string text) => throw new InvalidOperationException(text);
            }
            """;

        var error = Assert.ThrowsAny<Exception>(() => executor.Execute(new CompilationScenario(
            $"GenericFrameNames{target}", source, "EntryPoint", false, target, 0, [])
        {
            EmitPortablePdb = true,
            EmitStackTrace = true,
            Optimization = FinalWasmOptimization.O0,
        }));

        Assert.All(
            [
                "Box`1::Read in Safe/GenericNames.cs:line 77",
                "Box`1::Map",
                "Box`1::get_Item",
                "Box`1::IReader<T>.ReadAs",
                "Inner`1::Read",
                "Cell`1::Read",
                "Made`1::.ctor",
                "Started`1::.cctor",
                "Tools::Convert",
                "Tools::Lambda",
                "<Lambda>b__",
                "Tools::<Local>g__Thrower|",
                "<Iterate>d__",
                "WaitAsync",
                "Tools::Unhandled",
            ],
            frame => Assert.Contains(frame, error.Message, StringComparison.Ordinal));
        Assert.DoesNotContain("::0x", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("[GenericFrameNames", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    [Trait("Issue", "64")]
    public void TerminalDiagnosticsCarryCapturedSourceLocation(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var error = Assert.ThrowsAny<Exception>(() => executor.Execute(
            new CompilationScenario(
                $"TerminalSourceLine{target}",
                """
                using System;

                public static class EntryPoint
                {
                    public static int Run(int input)
                    {
                #line 404 "Safe/TerminalTrace.cs"
                        throw new FormatException("terminal trace");
                #line default
                    }
                }
                """,
                "EntryPoint",
                false,
                target,
                0,
                [])
            {
                EmitPortablePdb = true,
                EmitStackTrace = true,
            }));

        Assert.Contains(
            "EntryPoint::Run in Safe/TerminalTrace.cs:line 404",
            error.Message,
            StringComparison.Ordinal);
    }
}
