// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// An access that moved still runs with the values it ran with, in the loop as in the loop's copy. What a rare block copies of
// the step and the test is checked again.
internal sealed class MovedProofCarrier : IMovedProofCarrier
{
    public CilMethodBody Carry(CilMethodBody source, MovedCode moved)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(moved);
        var body = moved.Body;
        if (source.ArrayBoundsProof is not { } proof || !proof.Describes(source.Instructions, source.Locals, source.LocalSignatureTypes))
        {
            return body with { ArrayBoundsProof = null };
        }
        var places = moved.Places.ToLookup(place => source.Instructions[place.Source].Offset, place => body.Instructions[place.Place].Offset);
        return body with
        {
            ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, Moved(proof.AccessOffsets, places))
            {
                IndexOffsets = proof.IndexOffsets.SelectMany(pair => places[pair.Key].Select(place => (Place: place, Index: pair.Value)))
                    .ToImmutableDictionary(static index => index.Place, static index => index.Index),
                NonNullOffsets = Moved(proof.NonNullOffsets, places),
                InitializedOffsets = Moved(proof.InitializedOffsets, places),
                CheckedDimensions = [.. proof.CheckedDimensions.SelectMany(check => places[check.Offset].Select(place => (place, check.Dimension)))],
            },
        };
    }

    private static ImmutableHashSet<int> Moved(ImmutableHashSet<int> offsets, ILookup<int, int> places) => [.. offsets.SelectMany(offset => places[offset])];
}
