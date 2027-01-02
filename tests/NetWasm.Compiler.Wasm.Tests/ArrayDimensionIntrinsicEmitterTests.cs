// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Emission.Planning;

public sealed class ArrayDimensionIntrinsicEmitterTests
{
    [Fact]
    public void GetLowerBoundValidatesDimensionWithoutTreatingNegativeBoundsAsErrors()
    {
        var receivers = new RecordingReceiverValidator();
        var exceptions = new RecordingExceptionEmitter();
        var emitter = ThroughIntrinsicContract(new ArrayGetLowerBoundIntrinsicEmitter(
            receivers, WasmRuntimeImports.CreateCatalog(), exceptions));
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayGetLowerBound,
            [CliValueKind.ManagedReference, CliValueKind.I4]);

        emitter.Emit(request, GetCodeWriter(request.Instruction));

        Assert.NotNull(receivers.Local);
        Assert.Equal([ManagedExceptionKind.IndexOutOfRange], exceptions.Kinds);
        Assert.Contains(WasmOpcodes.I32GreaterThanOrEqualUnsigned, GetCodeBytes(request.Instruction));
        Assert.DoesNotContain(WasmOpcodes.I32LessThanSigned, GetCodeBytes(request.Instruction));
    }

    [Fact]
    public void ReceiverValidatorChecksForNullThroughItsCapability()
    {
        var addresses = new RecordingAddressEmitter();
        var exceptions = new RecordingExceptionEmitter();
        var validator = ThroughReceiverContract(
            new ArrayReceiverValidator(exceptions, addresses, new ReceiverNullProver()));
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayRank,
            [CliValueKind.ManagedReference]);

        validator.Validate(request, GetCodeWriter(request.Instruction), 3);

        Assert.Equal([AddressOperation.EqualZero], addresses.Operations);
        Assert.Equal([ManagedExceptionKind.NullReference], exceptions.Kinds);
    }

    // An array the analysis proved non-null, by a null test or an earlier access, has its rank read unchecked.
    [Fact]
    public void RankReadsAProvenArrayUnchecked()
    {
        var addresses = new RecordingAddressEmitter();
        var exceptions = new RecordingExceptionEmitter();
        var request = CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.ArrayRank, [CliValueKind.ManagedReference]);
        request = request with { Call = request.Call with { Instruction = WithNonNullProof(request.Instruction, stale: false) } };

        new ArrayRankIntrinsicEmitter(new ArrayReceiverValidator(exceptions, addresses, new ReceiverNullProver()), WasmRuntimeImports.CreateCatalog())
            .Emit(request, GetCodeWriter(request.Instruction));

        Assert.Empty(addresses.Operations);
        Assert.Empty(exceptions.Kinds);
        Assert.Contains(WasmOpcodes.Call, GetCodeBytes(request.Instruction));
    }

    [Fact]
    public void RankValidatesReceiverAndCallsRuntimeImport()
    {
        var receivers = new RecordingReceiverValidator();
        var emitter = ThroughIntrinsicContract(new ArrayRankIntrinsicEmitter(
            receivers,
            WasmRuntimeImports.CreateCatalog()));
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayRank,
            [CliValueKind.ManagedReference]);

        emitter.Emit(request, GetCodeWriter(request.Instruction));

        Assert.NotNull(receivers.Local);
        Assert.Contains(WasmOpcodes.Call, GetCodeBytes(request.Instruction));
    }

    [Fact]
    public void GetLengthValidatesReceiverAndRejectsInvalidDimensionResult()
    {
        var receivers = new RecordingReceiverValidator();
        var exceptions = new RecordingExceptionEmitter();
        var emitter = ThroughIntrinsicContract(new ArrayGetLengthIntrinsicEmitter(
            receivers,
            WasmRuntimeImports.CreateCatalog(),
            exceptions));
        var request = CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayGetLength,
            [CliValueKind.ManagedReference, CliValueKind.I4]);

        emitter.Emit(request, GetCodeWriter(request.Instruction));

        Assert.NotNull(receivers.Local);
        Assert.Equal([ManagedExceptionKind.IndexOutOfRange], exceptions.Kinds);
        Assert.Contains(WasmOpcodes.Call, GetCodeBytes(request.Instruction));
    }

    private static IArrayReceiverValidator ThroughReceiverContract(
        IArrayReceiverValidator validator) => validator;

    private static IRuntimeIntrinsicEmitter ThroughIntrinsicContract(
        IRuntimeIntrinsicEmitter emitter) => emitter;

    private sealed class RecordingReceiverValidator : IArrayReceiverValidator
    {
        public int? Local { get; private set; }

        public void Validate(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, int receiverLocal) =>
            Local = receiverLocal;
    }

    private sealed class RecordingAddressEmitter : IAddressInstructionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ProgramNumber address) => Emit(code, address.Value + address.Offset);

        public List<AddressOperation> Operations { get; } = [];

        public void Emit(IWasmInstructionWriter code, int constant) =>
            throw new NotSupportedException();

        public void Emit(IWasmInstructionWriter code, AddressOperation operation) =>
            Operations.Add(operation);
    }

    private sealed class RecordingExceptionEmitter : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }
}
