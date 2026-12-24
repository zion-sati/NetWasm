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

public sealed class IntegerDivRemIntrinsicEmitterTests
{
    private readonly List<string> _calls = [];

    [Fact]
    public void AResultThatWasPromotedIsStoredToItsLocals()
    {
        var request = DivRemFixtures.Request("i4", WasmTargetLayout.Wasm32, promoted: true);
        var code = GetCodeWriter(request.Instruction);

        Create().Emit(request, code);

        Assert.Equal(["read", "promoted 40 41"], _calls);
    }

    [Fact]
    public void AResultThatWasNotPromotedIsStoredToTheFrame()
    {
        var request = DivRemFixtures.Request("i4", WasmTargetLayout.Wasm32);
        var code = GetCodeWriter(request.Instruction);

        Create().Emit(request, code);

        Assert.Equal(["read", "frame"], _calls);
    }

    [Fact]
    public void ACallThatCannotBeReadWritesNothing()
    {
        var request = DivRemFixtures.Request("i4", WasmTargetLayout.Wasm32);
        var code = GetCodeWriter(request.Instruction);
        var failure = new InvalidOperationException("not a division");

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => Create(failure).Emit(request, code)));

        Assert.Equal(["read"], _calls);
        Assert.Empty(Written(code));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new IntegerDivRemIntrinsicEmitter(null!, new Frames(_calls), new Promoted(_calls)));
        Assert.Throws<ArgumentNullException>(() => new IntegerDivRemIntrinsicEmitter(new Operations(_calls, null), null!, new Promoted(_calls)));
        Assert.Throws<ArgumentNullException>(() => new IntegerDivRemIntrinsicEmitter(new Operations(_calls, null), new Frames(_calls), null!));
    }

    private IntegerDivRemIntrinsicEmitter Create(InvalidOperationException? failure = null) =>
        new(new Operations(_calls, failure), new Frames(_calls), new Promoted(_calls));

    private sealed class Operations(List<string> calls, InvalidOperationException? failure) : IDivRemOperationReader
    {
        public DivRemOperation Read(RuntimeIntrinsicEmissionRequest request)
        {
            calls.Add("read");
            return failure is null ? new(request, DivRemFixtures.Element("i4"), 4, false, false, 1, 2, 3) : throw failure;
        }
    }

    private sealed class Frames(List<string> calls) : IDivRemFrameResultEmitter
    {
        public void Emit(DivRemOperation operation, IWasmInstructionWriter code) => calls.Add("frame");
    }

    private sealed class Promoted(List<string> calls) : IDivRemPromotedResultEmitter
    {
        public void Emit(DivRemOperation operation, TransientAggregateScalarLocals result, IWasmInstructionWriter code) =>
            calls.Add($"promoted {result.First} {result.Second}");
    }
}
