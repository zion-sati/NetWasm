// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A call's struct result that the next instruction stores whole goes from the call's results to its destination field
// by field: no method below reads the value back from memory with a vector load (a copy of a 24-byte value would), and
// those storing into an element, a field or through a reference keep no temporary, so they enter no value frame. The
// local stored into has its address taken, so it lives in the frame.
public sealed partial class CallResultStoreCompilationTests
{
    internal const string Source = """
        using System.Runtime.CompilerServices;

        public struct Wide { public long A; public double B; public byte C; }

        public sealed class Holder { public int Id; public Wide W; }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wide Make(int i) => new Wide { A = i * 3L, B = i + 0.5, C = (byte)i };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Bump(ref Wide w) => w.A++;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ToElement(Wide[] values, int i) => values[i] = Make(i);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ToField(Holder holder, int i) => holder.W = Make(i);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ToReference(ref Wide target, int i) => target = Make(i);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ToLocal(int i)
            {
                var w = Make(i);
                Bump(ref w);
                return w.A + w.C;
            }

            public static int Run(int input)
            {
                var values = new Wide[4];
                var holder = new Holder();
                ToElement(values, 2);
                ToField(holder, 3);
                ToReference(ref values[1], input);
                return (int)(values[2].A + holder.W.A + values[1].A + ToLocal(7));
            }
        }
        """;

    private static readonly string[] Stores =
        ["$EntryPoint::ToElement", "$EntryPoint::ToField", "$EntryPoint::ToReference", "$EntryPoint::ToLocal"];

    private static readonly string[] Unframed =
        ["$EntryPoint::ToElement", "$EntryPoint::ToField", "$EntryPoint::ToReference"];

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    public void CallResultsStoredWholeAreNotReadBack(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"CallResultStore_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: preset));

        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        var functions = FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(static function => function.Name.StartsWith("$EntryPoint::", StringComparison.Ordinal))
            .ToDictionary(static function => function.Name, static function => function.Body);
        var names = string.Join(", ", functions.Keys.Order(StringComparer.Ordinal));
        Assert.All(Stores, name =>
        {
            Assert.True(functions.TryGetValue(name, out var body), $"{name} is not in the module: {names}");
            Assert.DoesNotContain("v128.load", body, StringComparison.Ordinal);
        });
        Assert.All(Unframed, name => Assert.False(FrameEnter().IsMatch(functions[name]), $"{name} enters a value frame:\n{functions[name]}"));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}
