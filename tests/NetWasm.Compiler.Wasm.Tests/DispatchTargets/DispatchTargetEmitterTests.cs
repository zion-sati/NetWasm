// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class DispatchTargetEmitterTests
{
    // A target whose call runs a type's initializer runs it first; one with its own code emits that and is not called.
    [Theory]
    [InlineData(false, false, "i32 3")]
    [InlineData(true, false, "i32 1,i32 3")]
    [InlineData(false, true, "i32 2")]
    [InlineData(true, true, "i32 1,i32 2")]
    public void ATargetRunsItsInitializerThenItsOwnCodeOrItsCall(bool initializes, bool intrinsic, string expected)
    {
        var target = new DispatchTargetModel(Reference("Derived"),
            Method(0x06000031, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void)));
        var actors = new Actors(initializes, intrinsic);
        var request = Request(target.Method, [CliValueKind.ManagedReference], 1);
        var call = Call(request);
        var functions = CreateFunctionIndexResolver();
        var code = new RecordingInstructionWriter();

        new DispatchTargetEmitter(actors, actors, actors, new Calls(actors)).Emit(call, target, code, functions);

        Assert.Equal(expected, string.Join(',', Written(code)));
        Assert.Same(target.Method.Definition, actors.Classified);
        Assert.Equal(target.Method.Definition.Key, actors.Found);
        if (initializes)
        {
            Assert.Equal(new(target.Method.Definition.DeclaringType, target.Method.DeclaringType,
                request.Instruction.Target.StaticInitializerGuards, IsMethodInvocation: true), actors.Initialized);
        }
        Assert.Equal((intrinsic ? (object)request : call, target, functions), actors.Emitted);
    }

    [Fact]
    public void NeedsACallAndATarget()
    {
        var actors = new Actors(false, false);
        var emitter = new DispatchTargetEmitter(actors, actors, actors, new Calls(actors));
        var method = Method(0x06000031, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));
        var code = new RecordingInstructionWriter();
        var functions = CreateFunctionIndexResolver();

        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, new(Reference("Base"), method), code, functions));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            Call(Request(method, [CliValueKind.ManagedReference], 1)), null!, code, functions));
    }

    private sealed class Actors(bool initializes, bool intrinsic) : IMethodInitializationTriggerClassifier, IStaticInitializationEmitter,
        IDispatchIntrinsicEmitterFinder, IDispatchIntrinsicEmitter
    {
        public MethodDefinitionModel? Classified { get; private set; }
        public StaticInitializationEmissionRequest? Initialized { get; private set; }
        public EntityKey Found { get; private set; }
        public (object Call, DispatchTargetModel Target, IFunctionIndexResolver Functions) Emitted { get; set; }

        public bool Classify(MethodDefinitionModel method)
        {
            Classified = method;
            return initializes;
        }

        public void Emit(StaticInitializationEmissionRequest request, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
        {
            Initialized = request;
            Mark(code, 1);
        }

        public IDispatchIntrinsicEmitter? Find(EntityKey method)
        {
            Found = method;
            return intrinsic ? this : null;
        }

        public void Emit(CallEmissionRequest request, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
        {
            Emitted = (request, target, functionIndices);
            Mark(code, 2);
        }
    }

    private sealed class Calls(Actors actors) : IDispatchTargetCallEmitter
    {
        public void Emit(DispatchCall call, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
        {
            actors.Emitted = (call, target, functionIndices);
            Mark(code, 3);
        }
    }
}
