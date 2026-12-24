// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.RectangularAddresses.RectangularAddressFixtures;

namespace NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

// An index is checked against its dimension's length unless an earlier access of the array proved it.
public sealed class DimensionBoundsCheckEmitterTests
{
    private readonly MarkingLengths _lengths = new(6000);
    private readonly MarkingThrows _throws = new();

    [Fact]
    public void ThrowsIndexOutOfRangeWhenTheIndexIsNotBelowTheLength()
    {
        var request = Request();
        var access = Access();

        new DimensionBoundsCheckEmitter(_lengths, _throws).Emit(Site(request), access, 11, 1, GetCodeWriter(request));

        Assert.Equal(
            [Get(11), I32(6001), Op(WasmOpcodes.I32GreaterThanOrEqualUnsigned), Throw(ManagedExceptionKind.IndexOutOfRange)],
            Written(request));
        Assert.Equal([1], _lengths.Dimensions);
        Assert.Equal([(ManagedExceptionKind.IndexOutOfRange, OptionalFunctionIndex.At(7))], _throws.Thrown);
    }

    [Fact]
    public void LeavesOutTheCheckTheProofMade()
    {
        var request = Request();
        var proof = ProofWithDimensions(request, (0, 1));

        new DimensionBoundsCheckEmitter(_lengths, _throws).Emit(Site(request, proof: proof), Access(), 11, 1, GetCodeWriter(request));

        Assert.Empty(Written(request));
    }

    [Fact]
    public void ChecksTheDimensionTheProofDidNotCover()
    {
        var request = Request();
        var proof = ProofWithDimensions(request, (0, 1));

        new DimensionBoundsCheckEmitter(_lengths, _throws).Emit(Site(request, proof: proof), Access(), 11, 0, GetCodeWriter(request));

        Assert.Equal(4, Written(request).Length);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new DimensionBoundsCheckEmitter(null!, _throws));
        Assert.Throws<ArgumentNullException>(() => new DimensionBoundsCheckEmitter(_lengths, null!));
    }

    private static RectangularShapeAccess Access() => new(new RecordingLayoutProvider().Provide(), null);
}
