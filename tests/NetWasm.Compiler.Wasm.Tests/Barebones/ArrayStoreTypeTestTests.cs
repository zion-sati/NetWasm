// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ArrayStores;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

public sealed class ArrayStoreTypeTestTests
{
    private static readonly CliTypeIdentity Node = CliTypeIdentity.Named(new("App"), "", "Node", false);
    private static readonly CliTypeIdentity Leaf = CliTypeIdentity.Named(new("App"), "", "Leaf", false);

    [Fact]
    public void ATestsTypesBecomeRunsOfTheirIds()
    {
        var planner = new ArrayStoreRunPlanner(new RecordingLayoutProvider(), new OneRun());

        var runs = Assert.Single(planner.Plan([new ArrayStoreTest(Node, [Leaf])]));

        Assert.Equal(new RecordingLayoutProvider().GetObjectLayout(Node).TypeId, runs.ElementTypeId);
        Assert.Equal([OneRun.Run], runs.Stored);
        Assert.Empty(planner.Plan([]));
    }

    // Zero, or for each array the program has: is this its element type, and is the value of a type it holds?
    [Fact]
    public void AStoreComparesTheValuesTypeWithTheListOfItsArray()
    {
        var code = new RecordingInstructionWriter();
        var elements = 0;
        var target = CreateInstructionModuleTarget() with { ArrayStores = [new(OneRun.Run.First, [OneRun.Run]), new(OneRun.Run.First, [OneRun.Run])] };

        new ListedArrayStoreTypeTest().Emit(CreateInstructionRequest(CilOperation.StoreArrayElement) with { Target = target }, code, 3, () => elements++);

        Assert.Equal(2, elements);
        byte[] one = [WasmOpcodes.I32Constant, WasmOpcodes.I32Equal, WasmOpcodes.LocalGet, WasmOpcodes.I32Constant, WasmOpcodes.I32Equal, WasmOpcodes.I32And, WasmOpcodes.I32Or];
        byte[] all = [WasmOpcodes.I32Constant, WasmOpcodes.LocalGet, WasmOpcodes.I32Load, WasmOpcodes.LocalSet, .. one, .. one];
        Assert.Equal(all, code.ToInstructions().Select(static instruction => instruction.Opcode));
    }

    // Every array holds its own element type alone, which the caller has compared.
    [Fact]
    public void AStoreWithoutAListFails()
    {
        var code = new RecordingInstructionWriter();

        new ListedArrayStoreTypeTest().Emit(CreateInstructionRequest(CilOperation.StoreArrayElement), code, 3, static () => Assert.Fail("not asked"));

        Assert.Equal(WasmOpcodes.I32Constant, Assert.Single(code.ToInstructions()).Opcode);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        Assert.Throws<ArgumentNullException>("typeLayouts", () => new ArrayStoreRunPlanner(null!, new OneRun()));
        Assert.Throws<ArgumentNullException>("runs", () => new ArrayStoreRunPlanner(new RecordingLayoutProvider(), null!));
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new RuntimeArrayStoreTypeTest(null!));
        var code = new RecordingInstructionWriter();
        IArrayStoreTypeTestEmitter[] tests = [new ListedArrayStoreTypeTest(), new RuntimeArrayStoreTypeTest(WasmRuntimeImports.CreateCatalog())];
        Assert.All(tests, test => Assert.Throws<ArgumentNullException>("request", () => { test.Emit(null!, code, 0, static () => { }); }));
    }

    private sealed class OneRun : ITypeTestRunPlanner
    {
        public static TypeRun Run { get; } = new(Id(7), Id(7), true);

        public TypeTestRuns Plan(CliTypeIdentity tested, System.Collections.Immutable.ImmutableArray<CliTypeIdentity> matching)
        {
            Assert.Equal((Node, Leaf), (tested, Assert.Single(matching)));
            return new([Run], []);
        }

        private static ProgramNumber Id(int value) => new(ProgramNumberKind.Type, value);
    }
}
