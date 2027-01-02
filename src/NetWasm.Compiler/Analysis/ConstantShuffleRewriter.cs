// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A shuffle whose indices are constant, Vector128.Shuffle(v, Vector128.Create(1, 0, 3, 2)) as written or as inlining
// leaves it (a sorting network's Exchange(v, Create(...), ...)), becomes one instruction holding them, which emission
// writes as Wasm's i8x16.shuffle.
internal sealed class ConstantShuffleRewriter(
    IShuffleSiteFinder sites,
    IConstantShuffleIndexFinder indices,
    IConstantShuffleReplacer replacer) : IMethodRewriteRule
{
    private readonly IShuffleSiteFinder _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IConstantShuffleIndexFinder _indices = indices ?? throw new ArgumentNullException(nameof(indices));
    private readonly IConstantShuffleReplacer _replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));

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
        List<CilInstruction>[]? replacements = null;
        foreach (var constant in constants)
        {
            if (_replacer.Replace(instructions[constant.Index], constant) is not { } shuffle) continue;
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[constant.Index - 1].Clear();
            replacements[constant.Index] = [shuffle];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }
}
