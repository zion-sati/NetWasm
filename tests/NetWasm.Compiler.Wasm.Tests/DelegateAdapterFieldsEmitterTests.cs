// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.ExpressionIntrinsicEmissionFixture;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class DelegateAdapterFieldsEmitterTests
{
    [Theory]
    [InlineData("layouts")]
    [InlineData("objects")]
    public void ConstructorRejectsMissingDependency(string dependency)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);

        var error = Assert.Throws<ArgumentNullException>(() => new DelegateAdapterFieldsEmitter(
            dependency == "layouts" ? null! : fixture.Layouts,
            dependency == "objects" ? null! : fixture.Layouts));

        Assert.Equal(dependency, error.ParamName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StoresTheTargetAndTheMethodIdThenMakesTheDelegateTheResult(bool memory64)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64);
        var factory = Method("Factory", CliValueKind.ManagedReference, parameters: [CliValueKind.ManagedReference]);
        var plan = new ObjectArrayDelegateAdapterPlan(
            factory, Type("Delegate"), Method("Invoke", CliValueKind.I4), Method("Adapter", CliValueKind.I4), true);
        var request = fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, factory, plan);

        Assert.IsAssignableFrom<IDelegateAdapterFieldsEmitter>(new DelegateAdapterFieldsEmitter(fixture.Layouts, fixture.Layouts))
            .Emit(request, fixture.Writer, plan);

        var temporary = request.Instruction.Context.ObjectTemporary;
        var argument = request.Local(0, CliValueKind.ManagedReference);
        Assert.Equal(8, fixture.Code.Length);
        Assert.Equal(Local(WasmOpcodes.LocalGet, temporary), fixture.Code[0]);
        Assert.Equal(Local(WasmOpcodes.LocalGet, argument), fixture.Code[1]);
        var targetStore = Assert.Single(fixture.Code, i => i.Operand?.Offset == fixture.Layouts.DelegateTargetOffset &&
            i.Opcode == (memory64 ? WasmOpcodes.I64Store : WasmOpcodes.I32Store));
        Assert.Equal((uint)(memory64 ? 3 : 2), targetStore.Operand!.Alignment);
        Assert.Equal(Local(WasmOpcodes.LocalGet, temporary), fixture.Code[3]);
        // The id is the method's slot in the function table, which an edit elsewhere may move.
        Assert.Equal(WasmInstruction.Constant(new(ProgramNumberKind.TableSlot, 71), wide: false), fixture.Code[4]);
        Assert.Equal(WasmOpcodes.I32Store, fixture.Code[5].Opcode);
        Assert.Equal((uint)fixture.Layouts.DelegateMethodIdOffset, fixture.Code[5].Operand!.Offset);
        Assert.Equal(Local(WasmOpcodes.LocalGet, temporary), fixture.Code[6]);
        Assert.Equal(Local(WasmOpcodes.LocalSet, argument), fixture.Code[7]);
        Assert.Equal([plan.Target], fixture.Functions.Methods);
    }
}
