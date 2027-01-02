// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

// An edit that adds or removes strings changes no other method, so its compile analyzes only what was edited since the program
// was kept. The module is a clean build's.
public sealed class KeptProgramCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;

        public interface ITeller { string Tell(); }
        public sealed class Loud(string text) : ITeller { public string Tell() => text + "!"; }
        public sealed class Quiet : ITeller { public string Tell() => "..."; }

        public static class EntryPoint
        {
            private static readonly List<ITeller> s_tellers = [new Loud("one"), new Quiet()];

            public static int Run(int input)
            {
                var total = Text(input).Length + Other().Length;
                try { foreach (var teller in s_tellers) total += Told(teller, input); }
                catch (InvalidOperationException error) when (error.Message == "none") { total = Text(-1).Length; }
                return total;
            }

            private static string Text(int value) => TEXT;
            private static string Other() => "kept";
            private static int Told(ITeller teller, int input) { TOLD return teller.Tell().Length; }
        }
        """;

    private const string FromLast = "analysis: from the last compile's program";
    private const string Patched = "early cutoff: patched ";
    private const string Whole = "analysis: every method (";

    // Each row is the edits in turn: the text, a statement before the call and how its compile starts.
    public static TheoryData<string[][]> Edits => new()
    {
        { [["value > 3 ? \"abc\" : \"de\"", "", FromLast], ["value > 3 ? \"abc\" : \"changed\"", "", FromLast]] },
        // A string another method loads, and then none of its own.
        { [["value > 3 ? \"kept\" : \"de\"", "", FromLast], ["value > 3 ? \"\" : \"kept\"", "", FromLast], ["value > 3 ? \"kept\" : \"kept\"", "", FromLast]] },
        // The program that was kept has the method an early cutoff patched as it was.
        { [["\"text\"", "if (input == 9) return 3;", Patched], ["\"other text\"", "if (input == 9) return 3;", FromLast], ["\"other text\"", "if (input == 10) return 3;", Patched]] },
        // A string only a comparison with null reads is not loaded.
        { [["\"text\"", "if (input == 9) return (input > 20 ? \"ten apples\" : null) is null ? 1 : 2;", Patched]] },
        // The call the receiver flow dispatches moves with the strings before it.
        { [["\"text\"", "if (input == 9) throw new InvalidOperationException(\"ten apples\");", Whole],
            ["\"text\"", "if (input == 1000) throw new InvalidOperationException(\"twelve apples\");", FromLast]] },
        // What a method adds besides strings is for a whole analysis.
        { [["value > 3 ? \"abc\" : string.Concat(Other(), \"de\", Other())", "", Whole], ["value > 3 ? \"other\" : string.Concat(Other(), \"de\", Other())", "", FromLast]] },
        // Emission asks for the bodies of methods the whole program's reductions rewrote.
        { [["(value > 3 ? \"abc\" : value.ToString()) + new Version(1, 2)", "", Whole], ["(value > 3 ? \"other\" : value.ToString()) + new Version(1, 2)", "", FromLast]] },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void AnEditOfStringsStartsFromTheLastCompilesProgram(string[][] edits) => Compiled(edits, verifies: false);

    // The program is compared with the one a whole analysis gives.
    [Theory]
    [MemberData(nameof(Edits))]
    public void VerificationAnalyzesTheWholeProgramToo(string[][] edits) => Compiled(edits, verifies: true);

    private static void Compiled(string[][] edits, bool verifies)
    {
        using var assets = TestAssets.Create();
        var obj = Path.Combine(assets.Directory, "obj");
        foreach (var target in (WasmTarget[])[WasmTarget.Wasm32, WasmTarget.Wasm64])
        {
            foreach (var edit in edits.Prepend(["\"text\"", "", Whole]))
            {
                var source = Source.Replace("TEXT", edit[0], StringComparison.Ordinal).Replace("TOLD", edit[1], StringComparison.Ordinal);
                var options = new CompilerOptions(assets.CompileOptimizedSource("KeptEdits", source), [assets.CoreLib], "EntryPoint", "Run", [], target,
                    Optimization: FinalWasmOptimization.O0);
                using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();

                var module = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options with
                {
                    IntermediateOutputPath = Path.Combine(obj, target.ToString()),
                    CompiledUnits = true,
                    VerifyCompiledUnits = verifies,
                });

                var report = File.ReadAllText(Path.Combine(obj, target.ToString(), "netwasm-units", "last-inputs.txt"));
                Assert.True(NetWasmCompiler.Compile(options).ApplicationModule.AsSpan().SequenceEqual(module.ApplicationModule), $"{edit[0]}; {edit[1]}: the module differs from a clean build's: {report}");
                Assert.True(verifies && edit[2] != FromLast || report.Contains(edit[2], StringComparison.Ordinal), $"{edit[0]}; {edit[1]}: {report}");
            }
        }
    }
}
