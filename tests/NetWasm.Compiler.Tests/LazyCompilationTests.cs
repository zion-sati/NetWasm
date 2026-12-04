// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Lazy<T> in each thread-safety mode: the value made once, the factory's exception cached except under PublicationOnly,
// a recursive Value, the parameterless constructor path and its uncached failure, and upstream's messages. Every expected
// value is what desktop .NET 11 returns for the same source (it returns 42 there).
public sealed class LazyCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void BehavesAsDesktopDoes(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var result = executor.Execute(new CompilationScenario(
            "LazyUpstream", Source, "LazyUpstream.EntryPoint", optimize, target, 41, []));

        Assert.Equal(42, result);
    }

    private const string Source = """
        using System;
        using System.Threading;
        namespace LazyUpstream;
        public sealed class Widget { public static int Made; public readonly int Id; public Widget() { Id = ++Made; } }
        public static class EntryPoint
        {
            private static Lazy<int>? s_recursive;

            public static int Run(int input)
            {
                var calls = 0;
                var lazy = new Lazy<int>(() => ++calls + input);
                if (lazy.IsValueCreated || lazy.ToString() != "Value is not created.") return 1;
                if (lazy.Value != 42 || lazy.Value != 42 || calls != 1 || !lazy.IsValueCreated || lazy.ToString() != "42") return 2;

                foreach (var mode in new[] { LazyThreadSafetyMode.None, LazyThreadSafetyMode.PublicationOnly, LazyThreadSafetyMode.ExecutionAndPublication })
                {
                    var attempts = 0;
                    var failing = new Lazy<int>(() => { attempts++; throw new InvalidOperationException("boom " + attempts); }, mode);
                    string? first = null, second = null;
                    try { _ = failing.Value; } catch (InvalidOperationException e) { first = e.Message; }
                    try { _ = failing.Value; } catch (InvalidOperationException e) { second = e.Message; }
                    // None and ExecutionAndPublication cache the factory's exception; PublicationOnly runs the factory again.
                    var expectedSecond = mode == LazyThreadSafetyMode.PublicationOnly ? "boom 2" : "boom 1";
                    if (first != "boom 1" || second != expectedSecond || failing.IsValueCreated) return 10 + (int)mode;
                }

                s_recursive = new Lazy<int>(() => s_recursive!.Value + 1);
                try { _ = s_recursive.Value; return 20; }
                catch (InvalidOperationException e) when (e.Message == "ValueFactory attempted to access the Value property of this instance.") { }
                // The recursion is cached as the factory's exception.
                try { _ = s_recursive.Value; return 21; } catch (InvalidOperationException) { }

                var widgets = new Lazy<Widget>();
                if (Widget.Made != 0 || widgets.Value.Id != 1 || widgets.Value.Id != 1 || Widget.Made != 1) return 30;
                var noCtor = new Lazy<string>();
                try { _ = noCtor.Value; return 31; }
                catch (MissingMemberException e) when (e.Message == "The lazily-initialized type does not have a public, parameterless constructor.") { }
                // A failed parameterless construction is not cached: it throws again.
                try { _ = noCtor.Value; return 32; } catch (MissingMemberException) { }

                var given = new Lazy<string>("ready");
                if (!given.IsValueCreated || given.Value != "ready" || given.ToString() != "ready") return 40;
                try { _ = new Lazy<int>(() => 1, (LazyThreadSafetyMode)7); return 41; }
                catch (ArgumentOutOfRangeException e) when (e.ParamName == "mode" && e.Message.StartsWith("The mode argument specifies an invalid value.")) { }
                try { _ = new Lazy<int>((Func<int>)null!); return 42; } catch (ArgumentNullException e) when (e.ParamName == "valueFactory") { }
                var unsafeLazy = new Lazy<int>(() => 7, isThreadSafe: false);
                if (unsafeLazy.Value != 7) return 43;
                var nullValue = new Lazy<object?>(() => null);
                if (nullValue.ToString() != "Value is not created." || nullValue.Value is not null) return 44;
                try { _ = nullValue.ToString(); return 45; } catch (NullReferenceException) { }

                string? target = null;
                var made = 0;
                if (LazyInitializer.EnsureInitialized(ref target, () => { made++; return "x"; }) != "x" ||
                    LazyInitializer.EnsureInitialized(ref target, () => { made++; return "y"; }) != "x" || made != 1) return 50;
                return 42;
            }
        }
        """;
}
