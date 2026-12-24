// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A shuffle whose indices are constant, Vector128.Shuffle(v, Vector128.Create(1, 0, 3, 2)) as written or as inlining
// leaves it (a sorting network's Exchange(v, Create(...), ...)), becomes one ShuffleConstant holding its byte lanes,
// which emission writes as Wasm's i8x16.shuffle. The general shuffle builds its indices lane by lane, clamps them,
// scales them to bytes and swizzles; Binaryen folds that to a swizzle by a constant, which Wasmtime runs as two constant
// loads, a saturating add and a pshufb on x64, where the immediate shuffle is one pshufd for a lane permutation.
//
// An index past the last lane reads zero, as Shuffle defines; so does one of ShuffleNative, which may read anything there.
internal sealed class ConstantShuffleRewriter(
    IShuffleSiteFinder sites,
    IConstantShuffleIndexFinder indices,
    IShuffleLaneComposer lanes) : IMethodRewriteRule
{
    private readonly IShuffleSiteFinder _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IConstantShuffleIndexFinder _indices = indices ?? throw new ArgumentNullException(nameof(indices));
    private readonly IShuffleLaneComposer _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Proofs name instructions by offset, which the rewrite renumbers; they are made after it.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null || body.ArrayStoreProof is not null)
        {
            return body;
        }
        var found = _sites.Find(body);
        if (found.IsEmpty)
        {
            return body;
        }
        var constants = _indices.Find(body, found);
        if (constants.IsEmpty)
        {
            return body;
        }
        var instructions = body.Instructions;
        List<CilInstruction>[] replacements = [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        foreach (var (index, laneSize, indices) in constants)
        {
            replacements[index - 1].Clear();
            replacements[index] = [instructions[index] with
            {
                Operation = CilOperation.ShuffleConstant,
                Operand = _lanes.Compose(indices, laneSize),
            }];
        }
        return RenumberedInstructions.Splice(body, replacements);
    }
}
