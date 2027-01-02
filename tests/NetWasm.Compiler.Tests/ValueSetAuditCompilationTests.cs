// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// The value set audit (VALUE_SET_REACHABILITY_DESIGN.md, 5.3): code the value sets would leave out stays in the program and
// fails where it starts. A program whose values the analysis finds runs as without the audit.
public sealed class ValueSetAuditCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AuditedNodesRunAsWithoutTheAudit(WasmTarget target, FinalWasmOptimization optimization) =>
        Assert.Equal(8, Run(ValueSetReportCompilationTests.Nodes, 7, target, optimization));

    // A source the analysis missed would leave Negate's code out, and the audit would fail there.
    [Theory]
    [InlineData("Unsafe.As<Kind, int>(ref node.Kind) = input;")]
    [InlineData("ref var kind = ref node.Kind; kind = (Kind)input;")]
    [InlineData("node.Kind = (Kind)(input * 1);")]
    [InlineData("node.Kind = (Kind)(object)(Kind)input;")]
    [InlineData("node.Kind = new[] { Kind.Add, (Kind)input }[1];")]
    [InlineData("Func<int, Kind> kind = static value => (Kind)value; node.Kind = kind(input);")]
    [InlineData("var pair = new Pair { Kind = (Kind)input }; var copy = pair; node.Kind = copy.Kind;")]
    [InlineData("node.Kind = Enum.Parse<Kind>(input.ToString());")]
    public void AValueFromElsewhereRunsItsCode(string statement) =>
        Assert.Equal(-1, Run(ValueSetReportCompilationTests.Changing(statement), 1, WasmTarget.Wasm32, FinalWasmOptimization.Oz));

    // Unsafe.As does not check its claim, and a node written as another class is undefined behavior that no value shows.
    // The program makes nodes of two kinds, so no other optimization decides a node's kind.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AValueTheAnalysisCannotSeeFailsTheAudit(WasmTarget target, FinalWasmOptimization optimization)
    {
        Fails(Unseen, target, optimization);
    }

    // A program that catches every exception still fails, once the method its host called returns.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void AStopTheProgramCatchesFailsTheAudit(WasmTarget target, FinalWasmOptimization optimization) =>
        Fails(Unseen.Replace("public static int Run(int input)", """
            public static int Run(int input)
            {
                try { return Caught(input); }
                catch (Exception) { return 0; }
            }

            private static int Caught(int input)
            """, StringComparison.Ordinal), target, optimization);

    private static readonly string Unseen = ValueSetReportCompilationTests.Changing(
        "Twin.Write(node, input); if (input > 100) node = new Node(Kind.Call, node);") + """

        public sealed class Twin
        {
            public int Kind;
            public Twin? Next;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Write(object node, int input) => Unsafe.As<Twin>(node).Kind = input;
        }
        """;

    private static void Fails(string source, WasmTarget target, FinalWasmOptimization optimization)
    {
        var failure = Assert.ThrowsAny<Exception>(() => Run(source, 1, target, optimization));
        Assert.Contains("NetWasm value set audit: ", failure.Message, StringComparison.Ordinal);
    }

    private static int Run(string source, int input, WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileUnsafeSource("ValueSetAuditFixture", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: optimization)
        {
            ValueSetAudit = true,
        });
        return ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd);
    }
}
