// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.ExpressionIntrinsicEmissionFixture;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class DelegateAdapterAllocationEmitterTests
{
    [Theory]
    [InlineData("addresses")]
    [InlineData("types")]
    [InlineData("runtimeImports")]
    [InlineData("exceptions")]
    public void ConstructorRejectsMissingDependency(string dependency)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);

        var error = Assert.Throws<ArgumentNullException>(() => Create(fixture, dependency));

        Assert.Equal(dependency, error.ParamName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllocatesTheDelegateIntoTheObjectTemporaryAndThrowsOutOfMemoryWhereItFails(bool memory64)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64);
        var factory = Method("Factory", CliValueKind.ManagedReference, parameters: [CliValueKind.ManagedReference]);
        var plan = new ObjectArrayDelegateAdapterPlan(
            factory, Type("Delegate"), Method("Invoke", CliValueKind.I4), Method("Adapter", CliValueKind.I4), true);
        var request = fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, factory, plan);

        Create(fixture).Emit(request, fixture.Writer, plan);

        var temporary = request.Instruction.Context.ObjectTemporary;
        Assert.Equal(plan.DelegateType, fixture.Layouts.ObjectIdentityRequest);
        Assert.Equal(memory64 ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant, fixture.Code[0].Opcode);
        Assert.Equal(16, memory64 ? fixture.Code[0].Operand!.Signed64Value : fixture.Code[0].Operand!.SignedValue);
        Assert.Equal(Local(WasmOpcodes.Call, fixture.Imports.Resolve(RuntimeImportSymbol.Allocate)), fixture.Code[2]);
        Assert.Equal(Local(WasmOpcodes.LocalSet, temporary), fixture.Code[3]);
        Assert.Equal(Local(WasmOpcodes.LocalGet, temporary), fixture.Code[4]);
        Assert.Equal(memory64 ? WasmOpcodes.I64EqualZero : WasmOpcodes.I32EqualZero, fixture.Code[5].Opcode);
        Assert.Equal(WasmOpcodes.If, fixture.Code[6].Opcode);
        Assert.Equal(WasmOpcodes.Throw, fixture.Code[7].Opcode);
        Assert.Equal(WasmOpcodes.End, fixture.Code[8].Opcode);
        Assert.Equal(9, fixture.Code.Length);
        Assert.Equal([ManagedExceptionKind.OutOfMemory], fixture.Exceptions.Kinds);
    }

    private static DelegateAdapterAllocationEmitter Create(ExpressionIntrinsicEmissionFixture fixture, string? missing = null) => new(
        missing == "addresses" ? null! : new AddressInstructionEmitter(fixture.Layouts),
        missing == "types" ? null! : fixture.Layouts,
        missing == "runtimeImports" ? null! : fixture.Imports,
        missing == "exceptions" ? null! : fixture.Exceptions);
}
