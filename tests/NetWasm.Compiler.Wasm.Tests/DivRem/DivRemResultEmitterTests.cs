// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;

namespace NetWasm.Compiler.Wasm.Tests.DivRem;

public sealed class DivRemResultEmitterTests
{
    private readonly MarkingGuards _guards = new();

    [Theory]
    [InlineData("i4", false)]
    [InlineData("u1", false)]
    [InlineData("i8", false)]
    [InlineData("nativeint", true)]
    public void AFrameResultStoresTheQuotientThenTheRemainderToTheFrameTemporary(string primitive, bool wide)
    {
        var target = wide ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32;
        var operation = DivRemFixtures.Operation(primitive, target);
        var code = GetCodeWriter(operation.Request.Instruction);
        var addresses = new MarkingAddresses();
        var result = operation.Request.Local(0, CliValueKind.ValueType);

        new DivRemFrameResultEmitter(new RecordingLayoutProvider(target), addresses, _guards).Emit(operation, code);

        Assert.Equal([0], addresses.Offsets);
        Assert.Same(operation, _guards.Asked.Single());
        Assert.Equal(
            [
                $"get {operation.Left}", $"set {operation.SavedLeft}", Op(WasmOpcodes.Drop), $"set {result}", Op(WasmOpcodes.Select),
                $"get {result}", $"get {operation.SavedLeft}", $"get {operation.Right}", Op(operation.DivideOpcode),
                .. Store(operation, target, 0),
                $"get {result}", $"get {operation.SavedLeft}", $"get {result}",
                .. Load(operation, target, 0),
                $"get {operation.Right}", Op(operation.MultiplyOpcode), Op(operation.SubtractOpcode),
                .. Store(operation, target, operation.ElementSize),
            ],
            Written(code));
    }

    [Theory]
    [InlineData("i4", false)]
    [InlineData("u8", false)]
    [InlineData("nativeuint", true)]
    public void APromotedResultStoresTheQuotientAndTheRemainderToItsTwoLocals(string primitive, bool wide)
    {
        var target = wide ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32;
        var operation = DivRemFixtures.Operation(primitive, target, promoted: true);
        var code = GetCodeWriter(operation.Request.Instruction);

        new DivRemPromotedResultEmitter(_guards).Emit(operation, new TransientAggregateScalarLocals(40, 41), code);

        Assert.Same(operation, _guards.Asked.Single());
        Assert.Equal(
            [
                $"get {operation.Left}", $"set {operation.SavedLeft}", Op(WasmOpcodes.Select),
                $"get {operation.SavedLeft}", $"get {operation.Right}", Op(operation.DivideOpcode), "set 40",
                $"get {operation.SavedLeft}", "get 40", $"get {operation.Right}", Op(operation.MultiplyOpcode), Op(operation.SubtractOpcode), "set 41",
            ],
            Written(code));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);

        Assert.Throws<ArgumentNullException>(() => new DivRemFrameResultEmitter(null!, new MarkingAddresses(), _guards));
        Assert.Throws<ArgumentNullException>(() => new DivRemFrameResultEmitter(layouts, null!, _guards));
        Assert.Throws<ArgumentNullException>(() => new DivRemFrameResultEmitter(layouts, new MarkingAddresses(), null!));
        Assert.Throws<ArgumentNullException>(() => new DivRemPromotedResultEmitter(null!));
    }

    // The store and load are the managed memory emitter's own, so they are asked of it as the emitter asks.
    private static string[] Store(DivRemOperation operation, WasmTargetLayout target, int offset)
    {
        var code = new RecordingInstructionWriter();
        ManagedMemoryEmitter.EmitStoreByType(code, target, offset, operation.Element, operation.ElementSize);
        return Written(code);
    }

    private static string[] Load(DivRemOperation operation, WasmTargetLayout target, int offset)
    {
        var code = new RecordingInstructionWriter();
        ManagedMemoryEmitter.EmitLoadByType(code, target, offset, operation.Element, operation.ElementSize);
        return Written(code);
    }

    private sealed class MarkingAddresses : IValueFrameAddressEmitter
    {
        public List<int> Offsets { get; } = [];

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int offset)
        {
            Offsets.Add(offset);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
        }

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, FilterCapture capture) =>
            throw new InvalidOperationException("A DivRem result is never a filter capture.");
    }
}
