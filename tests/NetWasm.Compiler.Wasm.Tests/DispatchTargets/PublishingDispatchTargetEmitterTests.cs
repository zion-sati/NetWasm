// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class PublishingDispatchTargetEmitterTests
{
    // The roots (400) are published ahead of the target that may collect, not ahead of an idle one, and by no target where
    // the call has published them.
    [Theory]
    [InlineData(true, false, "i32 400,i32 300")]
    [InlineData(true, true, "i32 300")]
    [InlineData(false, false, "i32 300")]
    public void ATargetThatMayCollectPublishesWhatTheCallLeftToIt(bool leaves, bool idle, string expected)
    {
        var method = Method(0x06000031, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));
        var target = new DispatchTargetModel(Reference("Derived"), method);
        var request = Request(method, [CliValueKind.ManagedReference], 1);
        var offset = request.Instruction.Instruction.Offset;
        var point = new SafepointRootMap(offset, [new(RootSourceKind.Local, 0)], []) { IdleTargets = [idle ? method.CanonicalName : "other"] };
        request = request with
        {
            LeavesRootsToTargets = leaves,
            Instruction = request.Instruction with
            {
                Context = request.Instruction.Context with
                {
                    RootMap = new(EntryKey, [], ImmutableDictionary<int, SafepointRootMap>.Empty.Add(offset, point)),
                },
            },
        };
        var call = Call(request);
        var targets = new Targets();
        var code = new RecordingInstructionWriter();

        new PublishingDispatchTargetEmitter(targets, new Roots()).Emit(call, target, code, CreateFunctionIndexResolver());

        Assert.Equal(expected, string.Join(',', Written(code)));
        Assert.Equal([(call, target)], targets.Emitted);
    }

    [Fact]
    public void NeedsItsPartsACallAndATarget()
    {
        var emitter = new PublishingDispatchTargetEmitter(new Targets(), new Roots());
        var method = Method(0x06000031, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));
        var code = new RecordingInstructionWriter();
        var functions = CreateFunctionIndexResolver();

        Assert.Throws<ArgumentNullException>(() => new PublishingDispatchTargetEmitter(null!, new Roots()));
        Assert.Throws<ArgumentNullException>(() => new PublishingDispatchTargetEmitter(new Targets(), null!));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, new(Reference("Base"), method), code, functions));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            Call(Request(method, [CliValueKind.ManagedReference], 1)), null!, code, functions));
    }

    private sealed class Roots : IRootPublicationEmitter
    {
        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, bool constructorCall = false) => Mark(code, 400);
    }
}
