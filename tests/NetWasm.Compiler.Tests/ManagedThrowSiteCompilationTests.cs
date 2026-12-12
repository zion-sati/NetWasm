// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Wasmtime saves every callee-saved register on each call to a function that contains a
// throw instruction. Throws therefore go through the module's shared throw functions, and
// only those and functions with their own handlers may hold a throw instruction.
public sealed partial class ManagedThrowSiteCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.ExceptionServices;

        public sealed class Holder
        {
            public int Value;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(Holder holder, bool read) => read ? holder.Value : 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Add(int left, int right, bool add) => add ? checked(left + right) : 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Element(int[] values, int index, bool read) => read ? values[index] : 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int First(int[] values) => values[0];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Positive(int value) =>
                value < 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Rethrow(Exception captured) => ExceptionDispatchInfo.Capture(captured).Throw();

            public static int Run(int input)
            {
                var holder = input == 1 ? null : new Holder { Value = 2 };
                var values = new[] { 3, 4 };
                var total = 0;
                var read = input >= 0;
                try { total += Read(holder!, read); } catch (NullReferenceException) { total += 10; }
                try { total += Add(input == 2 ? int.MaxValue : 5, 1, read); } catch (OverflowException) { total += 100; }
                try { total += Element(values, input == 3 ? 2 : 1, read); } catch (IndexOutOfRangeException) { total += 1000; }
                try { total += First(input == 5 ? new int[0] : values); } catch (IndexOutOfRangeException) { total += 1000000; }
                try { total += Positive(input == 4 ? -1 : 7); } catch (ArgumentOutOfRangeException) { total += 10000; }
                var original = new InvalidOperationException("kept");
                try { Rethrow(original); } catch (InvalidOperationException caught) when (ReferenceEquals(caught, original)) { total += 100000; }
                return total;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void MethodsThrowThroughTheSharedThrowFunction(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ManagedThrowSites", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);

        var functions = FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ')], Body: function))
            .ToArray();
        var throwing = functions
            .Where(static function => ThrowInstruction().IsMatch(function.Body) &&
                !function.Body.Contains("try_table", StringComparison.Ordinal))
            .Select(static function => function.Name)
            .ToArray();
        Assert.Equal(["$managed.throw", "$managed.rethrow"], throwing);
        foreach (var name in new[] { "Read", "Add", "Element", "First", "Positive" })
        {
            var body = Assert.Single(functions, function => function.Name == $"$EntryPoint::{name}").Body;
            Assert.Contains("call $managed.throw", body, StringComparison.Ordinal);
        }
        // Above O0 a failed check inside a block, loop or if calls its kind's throw function, which passes managed.throw
        // the kind's tag; at None the check passes the tag itself, and no kind has a throw function.
        foreach (var (name, kind) in new[] { ("Read", "NullReference"), ("Add", "Overflow"), ("Element", "IndexOutOfRange") })
        {
            var body = Assert.Single(functions, function => function.Name == $"$EntryPoint::{name}").Body;
            Assert.Equal(preset != FinalWasmOptimization.None,
                body.Contains($"call $managed.throw.{kind}\n", StringComparison.Ordinal));
            Assert.Equal(preset == FinalWasmOptimization.None, UnfoldedThrow().IsMatch(body));
        }
        // A check at the body's top level passes the tag itself at every level.
        var first = Assert.Single(functions, static function => function.Name == "$EntryPoint::First").Body;
        Assert.Matches(UnfoldedThrow(), first);
        Assert.DoesNotContain("call $managed.throw.", first, StringComparison.Ordinal);
        // Only a kind some check throws has a throw function, and only above O0.
        var kindThrows = functions.Select(static function => function.Name)
            .Where(static name => name.StartsWith("$managed.throw.", StringComparison.Ordinal)).ToArray();
        Assert.Equal(preset == FinalWasmOptimization.None, kindThrows.Length == 0);
        Assert.Equal(preset == FinalWasmOptimization.None ? [] : FoldedKinds, FoldedKinds.Intersect(kindThrows));
        foreach (var kindThrow in kindThrows)
        {
            Assert.Contains(functions, function => function.Name != kindThrow &&
                function.Body.Contains($"call {kindThrow}\n", StringComparison.Ordinal));
        }

        foreach (var (input, expected) in new[]
            { (0, 100022), (1, 100030), (2, 100116), (3, 101018), (4, 110015), (5, 1100019) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static readonly string[] FoldedKinds =
        ["$managed.throw.NullReference", "$managed.throw.IndexOutOfRange", "$managed.throw.Overflow"];

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"^\s*throw\s", RegexOptions.Multiline)]
    private static partial Regex ThrowInstruction();

    [GeneratedRegex(@"call \$managed\.throw$", RegexOptions.Multiline)]
    private static partial Regex UnfoldedThrow();
}
