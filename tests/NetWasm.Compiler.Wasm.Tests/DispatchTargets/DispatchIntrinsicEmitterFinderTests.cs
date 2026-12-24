// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class DispatchIntrinsicEmitterFinderTests
{
    private static readonly DispatchIntrinsicRegistration EnumEquals = new(RuntimeIntrinsic.EnumEquals, new Emitter());

    // A method that is no intrinsic, or one dispatch has no code for, is called.
    [Fact]
    public void OnlyARegisteredIntrinsicHasItsOwnCode()
    {
        var finder = new DispatchIntrinsicEmitterFinder(new Intrinsics(), [EnumEquals]);

        Assert.Same(EnumEquals.Emitter, finder.Find(Key(1)));
        Assert.Null(finder.Find(Key(2)));
        Assert.Null(finder.Find(Key(3)));
    }

    [Fact]
    public void AnIntrinsicHasOneEmitter() =>
        Assert.Throws<ArgumentException>(() => new DispatchIntrinsicEmitterFinder(new Intrinsics(), [EnumEquals, EnumEquals]));

    [Fact]
    public void NeedsItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new DispatchIntrinsicEmitterFinder(null!, []));
        Assert.Throws<ArgumentNullException>(() => new DispatchIntrinsicEmitterFinder(new Intrinsics(), null!));
    }

    // Method 1 is EnumEquals, 2 StringLength, any other none.
    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == Key(1) ? RuntimeIntrinsic.EnumEquals : RuntimeIntrinsic.StringLength;
            return method == Key(1) || method == Key(2);
        }
    }

    private sealed class Emitter : IDispatchIntrinsicEmitter
    {
        public void Emit(CallEmissionRequest request, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
        {
        }
    }
}
