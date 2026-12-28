// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.RareBlocks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks.RareBlockKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class MovedProofCarrierTests
{
    // In the loop of the kit: a load ahead of it, an instruction that stays, one of the rare block, and one of its loads.
    private const int Ahead = 1;
    private const int Stays = 8;
    private const int Moves = 11;
    private const int LoadedAgain = 13;

    [Fact]
    public void WhatIsProvenOfAnInstructionFollowsItToItsNewPlace()
    {
        var body = Loop();
        body = body with
        {
            ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, [Ahead, Stays, Moves, LoadedAgain])
            {
                IndexOffsets = Enumerable.Range(0, 3).ToDictionary(static at => new[] { Ahead, Stays, Moves }[at], static at => new ArrayIndexOffset(at, at))
                    .ToImmutableDictionary(),
                NonNullOffsets = [Stays, LoadedAgain],
                InitializedOffsets = [Moves],
                CheckedDimensions = [(Stays, 1), (LoadedAgain, 0)],
            },
        };

        var moved = Outliner().Rewrite(body);

        var proof = moved.ArrayBoundsProof!;
        Assert.True(proof.Describes(moved.Instructions, moved.Locals, moved.LocalSignatureTypes));
        // The argument's load is where it was, and the call is behind the loop. No copy of either is proven.
        Assert.Equal([8, 20], proof.AccessOffsets.Order());
        Assert.Equal(CilOperation.Call, moved.Instructions[20].Operation);
        Assert.Equal([(8, new ArrayIndexOffset(1, 1)), (20, new ArrayIndexOffset(2, 2))],
            proof.IndexOffsets.OrderBy(static pair => pair.Key).Select(static pair => (pair.Key, pair.Value)));
        Assert.Equal([8], proof.NonNullOffsets);
        Assert.Equal([20], proof.InitializedOffsets);
        Assert.Equal([(8, 1)], proof.CheckedDimensions);
    }

    [Fact]
    public void AProofOfAnotherBodyIsDropped()
    {
        var body = Loop();
        body = body with { ArrayBoundsProof = new([], body.Locals, body.LocalSignatureTypes, [Stays]) };

        Assert.Null(Outliner().Rewrite(body).ArrayBoundsProof);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var carrier = new MovedProofCarrier();

        Assert.Throws<ArgumentNullException>(() => carrier.Carry(null!, new(Loop(), [])));
        Assert.Throws<ArgumentNullException>(() => carrier.Carry(Loop(), null!));
    }
}
