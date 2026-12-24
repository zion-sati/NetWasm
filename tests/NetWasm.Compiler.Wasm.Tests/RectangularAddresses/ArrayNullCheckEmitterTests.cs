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

// An array is checked for null unless the caller checked it, a loop entry did, or the method's proof says an earlier access did.
public sealed class ArrayNullCheckEmitterTests
{
    private readonly MarkingThrows _throws = new();

    [Fact]
    public void ThrowsNullReferenceWhenTheArrayIsNull()
    {
        var request = Request();

        Check(request, Site(request));

        Assert.Equal([Get(10), Address(AddressOperation.EqualZero), Throw(ManagedExceptionKind.NullReference)], Written(request));
        Assert.Equal([(ManagedExceptionKind.NullReference, OptionalFunctionIndex.At(7))], _throws.Thrown);
    }

    [Fact]
    public void LeavesOutTheCheckTheCallerMade()
    {
        var request = Request();

        Check(request, Site(request, arrayChecked: true));

        Assert.Empty(Written(request));
    }

    [Fact]
    public void LeavesOutTheCheckALoopEntryMade()
    {
        var context = CreateMethodEmissionContext() with
        {
            ArrayMetadata = ArrayMetadataCachingLayout.Empty with
            {
                Plan = ArrayMetadataCachingPlan.Empty with { CheckedAccesses = [0] },
            },
        };
        var request = Request(context: context);

        Check(request, Site(request));

        Assert.Empty(Written(request));
    }

    [Fact]
    public void LeavesOutTheCheckTheProofSaysAnEarlierAccessMade()
    {
        var request = WithNonNullProof(Request(), stale: false);

        Check(request, Site(request, proof: request.Header.ArrayBoundsProof));

        Assert.Empty(Written(request));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayNullCheckEmitter(null!, _throws));
        Assert.Throws<ArgumentNullException>(() => new ArrayNullCheckEmitter(new MarkingAddresses(), null!));
    }

    private void Check(InstructionEmissionRequest request, RectangularAddressSite site) =>
        new ArrayNullCheckEmitter(new MarkingAddresses(), _throws).Emit(site, GetCodeWriter(request));
}
