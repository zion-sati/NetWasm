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

// A site is the request, the array's type and element type, the array's local and the method's proof.
public sealed class RectangularAddressSiteReaderTests
{
    [Fact]
    public void ReadsTheTypesTheArrayLocalAndTheProof()
    {
        var request = Request(element: ReferenceType, rank: 3);
        var proof = ProofWithDimensions(request);
        var locals = new FakeLocals();
        var proofs = new FakeProofs(proof);
        var addressRequest = new RectangularArrayElementAddressRequest(request, 2, true);

        var site = new RectangularAddressSiteReader(locals, proofs).Read(addressRequest);

        Assert.Equal(addressRequest, site.Request);
        Assert.Equal(CliTypeIdentity.Array(ReferenceType, 3), site.ArrayType);
        Assert.Equal(ReferenceType, site.ElementType);
        Assert.Equal(102, site.ArrayLocal);
        Assert.Same(proof, site.Proof);
        Assert.Equal([(2, CliValueKind.ManagedReference)], locals.Reads);
        Assert.Equal(3, site.Rank);
        Assert.Equal(2, site.ArraySlot);
        Assert.Same(request, site.Instruction);
    }

    [Fact]
    public void ReadsNoProofWhenTheMethodHasNone()
    {
        var site = new RectangularAddressSiteReader(new FakeLocals(), new FakeProofs(null)).Read(new(Request(), 0));

        Assert.Null(site.Proof);
    }

    [Fact]
    public void RejectsAnInstructionWithNoArrayTypeOperand()
    {
        var request = CreateInstructionRequest(CilOperation.LoadRectangularArrayElement, [CliValueKind.ManagedReference, CliValueKind.I4]);
        var reader = new RectangularAddressSiteReader(new FakeLocals(), new FakeProofs(null));

        var exception = Assert.Throws<InvalidOperationException>(() => reader.Read(new(request, 0)));

        Assert.Contains("array type operand", exception.Message);
    }

    [Fact]
    public void RejectsAnInstructionWhoseTypeOperandIsNoArray()
    {
        var request = CreateInstructionRequest(
            CilOperation.LoadRectangularArrayElement, [CliValueKind.ManagedReference, CliValueKind.I4], new CilOperand.TypeIdentity(Int32Type));
        var reader = new RectangularAddressSiteReader(new FakeLocals(), new FakeProofs(null));

        Assert.Throws<InvalidOperationException>(() => reader.Read(new(request, 0)));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RectangularAddressSiteReader(null!, new FakeProofs(null)));
        Assert.Throws<ArgumentNullException>(() => new RectangularAddressSiteReader(new FakeLocals(), null!));
    }
}
