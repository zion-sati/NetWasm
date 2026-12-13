// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A routine of loops called once from a function of loops, the two together far over the loop-nest inlining limit: the
// module encoder hints the routine never to inline, so Binaryen keeps it a call, and the program computes as desktop
// .NET does. Called only to build an exception's message, the routine's loops are not its caller's, and it keeps no
// hint.
public sealed class LoopNestInliningCompilationTests
{
    private const int CallerLoops = 50;
    private const int CalleeLoops = 100;
    private const string HintSection = "binaryen.inline";

    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ARoutineOfLoopsStaysACallFromItsCallersLoops(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LoopNest", Program(throwing: false));
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: preset));

        Assert.Equal(0, Hints(result.ApplicationModule)[FunctionIndex(result.ApplicationModule, "Nest::Minor")]);

        // As desktop .NET computes them.
        foreach (var (input, expected) in new[] { (0, -750019170), (3, 620845153) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, result.StaticDataEnd));
        }
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ARoutineOfLoopsCalledOnlyToThrowIsNoLoopNestOfItsCaller(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LoopNestThrow", Program(throwing: true));
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: preset));

        Assert.False(Hints(result.ApplicationModule).ContainsKey(FunctionIndex(result.ApplicationModule, "Nest::Minor")));
    }

    // Minor's loops run once Run's have, over the array Run's leave, and its result joins Run's or, throwing, makes the
    // message of the exception Run throws for an input of 1,000.
    private static string Program(bool throwing)
    {
        var source = new StringBuilder();
        source.AppendLine("public static class Nest");
        source.AppendLine("{");
        source.AppendLine("    internal static int Minor(int[] a)");
        source.AppendLine("    {");
        source.AppendLine("        int s = 1;");
        for (var loop = 0; loop < CalleeLoops; loop++)
        {
            source.AppendLine(CultureInfo.InvariantCulture,
                $"        for (int i = 0; i < a.Length; i++) {{ s = s * 31 + (a[i] ^ {loop}); a[i] = (a[i] + s) & 0xFFFF; }}");
        }
        source.AppendLine("        return s;");
        source.AppendLine("    }");
        source.AppendLine("}");
        source.AppendLine("public static class EntryPoint");
        source.AppendLine("{");
        source.AppendLine("    public static int Run(int input)");
        source.AppendLine("    {");
        source.AppendLine("        var a = new int[16 + input];");
        source.AppendLine("        int s = 0;");
        for (var loop = 0; loop < CallerLoops; loop++)
        {
            source.AppendLine(CultureInfo.InvariantCulture,
                $"        for (int i = 0; i < a.Length; i++) {{ a[i] = (a[i] ^ s) + {loop}; s = s * 17 + a[i]; }}");
        }
        if (throwing)
        {
            source.AppendLine("        if (input == 1000) throw new System.InvalidOperationException(Nest.Minor(a).ToString());");
            source.AppendLine("        return s;");
        }
        else
        {
            source.AppendLine("        return s ^ Nest.Minor(a);");
        }
        source.AppendLine("    }");
        source.AppendLine("}");
        return source.ToString();
    }

    // The function-level inlining hint of each function the module hints: 0 never to inline, 127 always.
    private static Dictionary<uint, byte> Hints(byte[] module)
    {
        var hints = new Dictionary<uint, byte>();
        var (payload, at) = CustomSection(module, HintSection);
        var count = Leb(payload, ref at);
        for (var entry = 0u; entry < count; entry++)
        {
            var function = Leb(payload, ref at);
            Assert.Equal(1u, Leb(payload, ref at)); // One annotation,
            Assert.Equal(0u, Leb(payload, ref at)); // at the function, not an instruction,
            Assert.Equal(1u, Leb(payload, ref at)); // of one byte.
            hints[function] = payload[at++];
        }
        return hints;
    }

    // A function's index by the name section's function names.
    private static uint FunctionIndex(byte[] module, string name)
    {
        var (payload, at) = CustomSection(module, "name");
        while (at < payload.Length)
        {
            var kind = payload[at++];
            var size = (int)Leb(payload, ref at);
            var end = at + size;
            if (kind == 1)
            {
                var count = Leb(payload, ref at);
                for (var entry = 0u; entry < count; entry++)
                {
                    var index = Leb(payload, ref at);
                    var length = (int)Leb(payload, ref at);
                    if (Encoding.UTF8.GetString(payload, at, length) == name) return index;
                    at += length;
                }
            }
            at = end;
        }
        throw new InvalidOperationException($"{name} has no function name.");
    }

    // A custom section's payload and where its content starts, past the name.
    private static (byte[] Payload, int At) CustomSection(byte[] module, string name)
    {
        var at = 8;
        while (at < module.Length)
        {
            var id = module[at++];
            var size = (int)Leb(module, ref at);
            if (id == 0)
            {
                var payload = module[at..(at + size)];
                var start = 0;
                var length = (int)Leb(payload, ref start);
                if (Encoding.UTF8.GetString(payload, start, length) == name) return (payload, start + length);
            }
            at += size;
        }
        throw new InvalidOperationException($"The module has no {name} section.");
    }

    private static uint Leb(byte[] bytes, ref int at)
    {
        var value = 0u;
        for (var shift = 0; ; shift += 7)
        {
            var next = bytes[at++];
            value |= (uint)(next & 0x7F) << shift;
            if (next < 0x80) return value;
        }
    }
}
