// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Several loops in a row, each left by ways that never all meet: every way out used to hold the rest of the method, the
// later loops and their protected blocks too, so the code tripled with each. Counted as the protected blocks of the
// compiled method, which has the same ones for each statement: five statements have at most two and a half times those of
// two. No method needs the layout through dispatchers, which hides a layout in place that breaks the method's flow.
public sealed partial class LoopWaysThatNeverMeetGrowthTests
{
    // A protected block left for several places at once lays out what follows it more than once.
    private static readonly string[] LeftForSeveralPlaces = ["Catch", "Switch"];

    // The code after these was laid out once before too, so their counts show nothing. The corpus runs them.
    private static readonly string[] NeverRepeated = ["Return", "Awaited"];

    public static TheoryData<string, WasmTarget, FinalWasmOptimization> Cases()
    {
        var cases = new TheoryData<string, WasmTarget, FinalWasmOptimization>();
        foreach (var form in LoopWaysThatNeverMeet.Forms.Except(LeftForSeveralPlaces).Except(NeverRepeated))
        {
            foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            {
                cases.Add(form, target, FinalWasmOptimization.O3);
                cases.Add(form, target, FinalWasmOptimization.Oz);
            }
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void TheProtectedBlocksGrowWithTheStatements(string form, WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var two = ProtectedBlocks(assets, form, 2, target, preset);
        var five = ProtectedBlocks(assets, form, 5, target, preset);

        Assert.True(two > 0, $"{form} has no protected block");
        Assert.True(five * 2 <= two * 5, $"{form}: two statements {two} protected blocks, five {five}");
    }

    private static int ProtectedBlocks(TestAssets assets, string form, int statements, WasmTarget target, FinalWasmOptimization preset)
    {
        var assembly = assets.CompileOptimizedSource($"{form}{statements}", $$"""
            {{LoopWaysThatNeverMeet.Usings}}

            public static class EntryPoint
            {
                {{LoopWaysThatNeverMeet.Members}}

                {{LoopWaysThatNeverMeet.Method(form, statements)}}

                public static int Run(int input) =>
                    {{form}}(new List<int> { input, 3 }, new int[input], Own(input), input);
            }
            """);
        var trace = Path.Combine(assets.Directory, $"{form}{statements}.trace");
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset)
        {
            DiagnosticTracePath = trace,
        });
        Assert.DoesNotContain("no layout in place", File.ReadAllText(trace), StringComparison.Ordinal);
        var module = Path.Combine(assets.Directory, $"{form}{statements}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Where(function => function[..function.IndexOf('\n', StringComparison.Ordinal)].Contains(form, StringComparison.Ordinal))
            .Sum(function => ProtectedBlock().Count(function));
    }

    [GeneratedRegex(@"^  \(func ", RegexOptions.Multiline)]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"\btry_table\b")]
    private static partial Regex ProtectedBlock();
}
