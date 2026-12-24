// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class SharedVirtualDispatchCallEmitterTests
{
    private const uint Shared = 90;

    // The receiver checked, audited, then passed with the arguments to the declaration's shared function.
    [Theory]
    [InlineData(CliValueKind.Void)]
    [InlineData(CliValueKind.I8)]
    public void TheSharedFunctionTakesTheReceiverAndTheArguments(CliValueKind result)
    {
        var (request, audits, code) = Emit(MethodSignatureModel.Create(result, CliValueKind.I4),
            [CliValueKind.F8, CliValueKind.ManagedReference, CliValueKind.I4], argumentBase: 1);

        Assert.Equal(
        [
            "i32 100", "i32 200", $"get {ReceiverLocal}", $"get {Slot(request, 2, CliValueKind.I4)}", Op(WasmOpcodes.Call),
            .. result == CliValueKind.Void ? Array.Empty<string>() : [$"set {Slot(request, 1, result)}"],
        ], Describe(code));
        Assert.Equal(Shared, code.Single(static item => item.Opcode == WasmOpcodes.Call).Operand.UnsignedValue);
        Assert.Equal([CliValueKind.F8, .. result == CliValueKind.Void ? Array.Empty<CliValueKind>() : [result]], request.Instruction.Stack);
        Assert.Equal((ReceiverLocal, request.Instruction.Context.NumericTemporaryI4), (audits.Audited!.Value.Receiver, audits.Audited.Value.TypeId));
    }

    // A value type comes back in the call's place of the value frame, whose address becomes its stack value, or stays in
    // the shape's lanes.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReturnedValueIsLeftInItsFrameOrLanes(bool lanes)
    {
        var (request, _, code) = Emit(new MethodSignatureModel(Value("Pair"), []), [CliValueKind.ManagedReference], lanes: lanes);

        var frame = $"get {request.Instruction.Context.ValueFrame}";
        string[] place = lanes ? [frame] : [frame, "i32 24", Op(WasmOpcodes.I32Add)];
        Assert.Equal(
        [
            "i32 100", "i32 200", .. place, $"get {ReceiverLocal}", Op(WasmOpcodes.Call),
            .. lanes ? Array.Empty<string>() : [.. place, $"set {Slot(request, 0, CliValueKind.ValueType)}"],
        ], Describe(code));
        Assert.Equal([CliValueKind.ValueType], request.Instruction.Stack);
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        var layouts = new RecordingLayoutProvider();
        var receivers = new Receivers();
        var frames = CreateValueFrameAddresses(layouts);
        var arguments = new StackArgumentConventionFactory();
        var results = new BufferResultConventionFactory();
        var audits = new Audits();
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchCallEmitter(null!, receivers, frames, arguments, results, audits));
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchCallEmitter(layouts, null!, frames, arguments, results, audits));
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchCallEmitter(layouts, receivers, null!, arguments, results, audits));
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchCallEmitter(layouts, receivers, frames, null!, results, audits));
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchCallEmitter(layouts, receivers, frames, arguments, null!, audits));
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchCallEmitter(layouts, receivers, frames, arguments, results, null!));
        var emitter = new SharedVirtualDispatchCallEmitter(layouts, receivers, frames, arguments, results, audits);
        var request = Request(Method(0x06000030, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void)), [CliValueKind.ManagedReference], 1);
        var code = new RecordingInstructionWriter();
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, code, CreateFunctionIndexResolver()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(request, null!, CreateFunctionIndexResolver()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(request, code, null!));
    }

    private static (CallEmissionRequest Request, Audits Audits, ImmutableArray<WasmInstruction> Code) Emit(
        MethodSignatureModel signature, CliValueKind[] stack, int argumentBase = 0, bool lanes = false)
    {
        var layouts = new RecordingLayoutProvider();
        var method = Method(0x06000030, Reference("Base"), signature);
        var request = Request(method, stack, stack.Length - argumentBase, site: Site(method), context: ValueContext(24, lanes),
            argumentBase: argumentBase, indices: new FunctionIndexMap([], [], [], [])
            {
                SharedVirtualDispatches = ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add(method.CanonicalName, new((int)Shared)),
            });
        var (audits, code) = (new Audits(), new RecordingInstructionWriter());
        new SharedVirtualDispatchCallEmitter(layouts, new Receivers(), CreateValueFrameAddresses(layouts), new StackArgumentConventionFactory(),
            new BufferResultConventionFactory(), audits).Emit(request, code, CreateFunctionIndexResolver());
        return (request, audits, code.ToInstructions());
    }
}
