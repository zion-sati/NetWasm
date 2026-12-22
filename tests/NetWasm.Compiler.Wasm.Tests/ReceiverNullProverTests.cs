// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// A null check goes only where the proof is the body's own, covers the offset and holds the very instruction.
public sealed class ReceiverNullProverTests
{
    private readonly ReceiverNullProver _prover = new();

    [Fact]
    public void ABodyWithoutAProofProvesNothing() => Assert.False(_prover.Proves(Request()));

    [Fact]
    public void AProofOfTheInstructionProvesIt() =>
        Assert.True(_prover.Proves(WithNonNullProof(Request(), stale: false)));

    [Fact]
    public void AProofOfAnotherSnapshotProvesNothing() =>
        Assert.False(_prover.Proves(WithNonNullProof(Request(), stale: true)));

    [Fact]
    public void AProofOfAnotherOffsetProvesNothing()
    {
        var proven = WithNonNullProof(Request(), stale: false);

        Assert.False(_prover.Proves(proven with
        {
            Header = proven.Header with { ArrayBoundsProof = proven.Header.ArrayBoundsProof! with { NonNullOffsets = [] } },
        }));
    }

    [Fact]
    public void AnInstructionThatIsNotTheSnapshotsOwnIsNotProven()
    {
        var proven = WithNonNullProof(Request(), stale: false);

        Assert.False(_prover.Proves(proven with { Instruction = proven.Instruction with { OriginalOffset = 123 } }));
    }

    private static InstructionEmissionRequest Request() =>
        CreateInstructionRequest(CilOperation.LoadArrayLength, [CliValueKind.ManagedReference]);
}
