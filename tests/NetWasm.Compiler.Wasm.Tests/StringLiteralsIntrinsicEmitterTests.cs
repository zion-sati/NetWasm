// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class StringLiteralsIntrinsicEmitterTests
{
    private static readonly LiteralRange Layout = new();

    [Theory]
    [InlineData(RuntimeIntrinsic.StringLiteralsStart, 64)]
    [InlineData(RuntimeIntrinsic.StringLiteralsEnd, 96)]
    public void StoresTheAddressTheLayoutGives(RuntimeIntrinsic intrinsic, int address)
    {
        var addresses = new Addresses();
        IRuntimeIntrinsicEmitter emitter = intrinsic == RuntimeIntrinsic.StringLiteralsStart
            ? new StringLiteralsStartIntrinsicEmitter(Layout, addresses)
            : new StringLiteralsEndIntrinsicEmitter(Layout, addresses);
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(intrinsic, []);
        var writer = new Writer();

        emitter.Emit(request, writer);

        Assert.Equal([address], addresses.Constants);
        var store = Assert.Single(writer.Instructions);
        Assert.Equal(WasmOpcodes.LocalSet, store.Opcode);
        Assert.Equal((uint)request.Local(0, CliValueKind.NativeInt), store.Operand!.UnsignedValue);
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, writer));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(request, null!));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new StringLiteralsStartIntrinsicEmitter(null!, new Addresses()));
        Assert.Throws<ArgumentNullException>(() => new StringLiteralsStartIntrinsicEmitter(Layout, null!));
        Assert.Throws<ArgumentNullException>(() => new StringLiteralsEndIntrinsicEmitter(null!, new Addresses()));
        Assert.Throws<ArgumentNullException>(() => new StringLiteralsEndIntrinsicEmitter(Layout, null!));
    }

    private sealed class LiteralRange : IStaticDataLayout
    {
        public ProgramNumber StringLiteralsStart => new(ProgramNumberKind.StringLiteralsStart, 64);
        public ProgramNumber StringLiteralsEnd => new(ProgramNumberKind.StringLiteralsEnd, 96);
        public StringLayout GetStringLayout(string value) => throw new InvalidOperationException();
        public int StaticDataEnd => throw new InvalidOperationException();
        public int StaticRootTableAddress => throw new InvalidOperationException();
        public ImmutableArray<DataSegment> DataSegments => throw new InvalidOperationException();
    }

    private sealed class Addresses : IAddressInstructionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ProgramNumber address) => Emit(code, address.Value + address.Offset);

        public List<int> Constants { get; } = [];
        public void Emit(IWasmInstructionWriter code, int constant) => Constants.Add(constant);
        public void Emit(IWasmInstructionWriter code, AddressOperation operation) => throw new InvalidOperationException();
    }

    private sealed class Writer : IWasmInstructionWriter
    {
        public List<WasmInstruction> Instructions { get; } = [];
        public void Write(WasmInstruction instruction) => Instructions.Add(instruction);
    }
}
