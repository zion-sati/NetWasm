// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Every Options has a name, so the code for one without is left out. Then the compiler finds out that the program never makes an
// Options, and nothing stores the name any more: the name of an object there is none of is no null. Each program was analyzed
// again with no code left out.
public sealed class UnmadeObjectCompilationTests
{
    public static TheoryData<string, FinalWasmOptimization> Programs()
    {
        var data = new TheoryData<string, FinalWasmOptimization>();
        foreach (var name in Sources.Keys)
        {
            data.Add(name, FinalWasmOptimization.O1);
            data.Add(name, FinalWasmOptimization.Oz);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Programs))]
    public void AFieldOfAnObjectThatIsNeverMadeIsNotRead(string name, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("UnmadeObjectFixture", Program.Replace("$MAKES$", Sources[name].Makes, StringComparison.Ordinal)
            .Replace("$READS$", Sources[name].Reads, StringComparison.Ordinal));
        var trace = Path.Combine(assets.Directory, "trace.jsonl");
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            DiagnosticTracePath: trace, Optimization: optimization));

        Assert.DoesNotContain(File.ReadLines(Path.Combine(trace + ".passes", "compiler.log.jsonl")),
            static line => line.Contains("no code left out", StringComparison.Ordinal));
        Assert.Equal(14, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 4, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    private static readonly Dictionary<string, (string Makes, string Reads)> Sources = new()
    {
        // The object's code is still in the program, and never runs.
        ["code that never runs"] = ("Late(3)", "box.Options.Name == null ? 100 : box.Options.Name.Length"),
        // No code makes one, and the load reads as null.
        ["no code"] = ("Level() == 7", "box.Options.Name == null ? 100 : box.Options.Name.Length"),
        // The method runs on no object.
        ["a method"] = ("Level() == 7", "box.Options.Length()"),
    };

    private const string Program = """
        #nullable disable
        using System.Runtime.CompilerServices;

        public sealed class Options
        {
            public readonly string Name;

            public Options(string name) => Name = name;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Length() => Name == null ? 100 : Name.Length;
        }

        public struct Box
        {
            public Options Options;
            public int Count;
        }

        public static class EntryPoint
        {
            private static readonly Box[] Boxes = new Box[3];
            private static bool s_high;

            public static int Run(int count)
            {
                for (var index = 0; index < 3; index++) Boxes[index] = Make(count + index);
                var total = 0;
                foreach (var box in Boxes) total += Read(box);
                return total - 1;
            }

            private static int Read(in Box box) => box.Options == null ? box.Count : $READS$;

            private static Box Make(int count)
            {
                var box = new Box { Count = count };
                if ($MAKES$) box.Options = new Options("x");
                return box;
            }

            private static int Level()
            {
                if (s_high) return 7;
                return 3;
            }

            private static bool Late(int value)
            {
                var total = value;
                for (var index = 0; index < 2; index++) total += 0;
                return Pick(value, 5) > 10;
            }

            private static int Pick(int first, int second) => first < second ? first + second : first - second;
        }
        """;
}
