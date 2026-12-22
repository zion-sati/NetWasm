// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.PlatformGuards;

namespace NetWasm.Compiler.Metadata;

// FalseCalls maps each call proven false to the arguments it consumes, which the decoder pops before loading false.
internal sealed record PlatformGuardPlan(
    ImmutableHashSet<int> LiveOffsets,
    ImmutableDictionary<int, int> FalseCalls,
    ImmutableDictionary<int, int> BranchTargets,
    ImmutableDictionary<int, int> NextOffsets);

internal interface IPlatformGuardPlanner
{
    PlatformGuardPlan? Plan(MetadataAssemblySnapshot source, byte[] bytes,
        ImmutableArray<ExceptionRegion> regions);
}

// Strategy: prove only Boolean tests of fixed platform facts, along paths no other live path joins (Debug IL's
// joined || and && tests included, once their other arms are proven dead). Unknown instructions and other live entries
// stop the proof; ordinary binding then reports unsupported requirements. No application code is evaluated.
internal sealed class PlatformGuardPlanner(
    IRawCilInstructionReader instructions,
    IPlatformFalseCallFinder falseCallFinder,
    ILiveInstructionFinder liveFinder,
    ILivePredecessorFinder predecessorFinder,
    IGuardBranchProver prover) : IPlatformGuardPlanner
{
    private readonly IRawCilInstructionReader _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IPlatformFalseCallFinder _falseCallFinder = falseCallFinder ?? throw new ArgumentNullException(nameof(falseCallFinder));
    private readonly ILiveInstructionFinder _liveFinder = liveFinder ?? throw new ArgumentNullException(nameof(liveFinder));
    private readonly ILivePredecessorFinder _predecessorFinder = predecessorFinder ?? throw new ArgumentNullException(nameof(predecessorFinder));
    private readonly IGuardBranchProver _prover = prover ?? throw new ArgumentNullException(nameof(prover));

    public PlatformGuardPlan? Plan(MetadataAssemblySnapshot source, byte[] bytes,
        ImmutableArray<ExceptionRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(bytes);
        ImmutableArray<RawCilInstruction> raw;
        try { raw = _instructions.Read(bytes); }
        catch (BadImageFormatException) { return null; } // The normal decoder owns malformed-CIL diagnostics.
        if (raw.IsEmpty) return null;
        var falseCalls = _falseCallFinder.Find(source, bytes, raw, regions);
        if (falseCalls.Count == 0) return null;

        // Each round proves what it can through joins that only the path it follows still reaches, given the
        // branches earlier rounds proved; a proof only removes paths, so earlier proofs stay true and the rounds end.
        var indexes = raw.Select((instruction, index) => (instruction.Offset, Index: index))
            .ToDictionary(item => item.Offset, item => item.Index);
        var branches = new Dictionary<int, int>();
        var live = _liveFinder.Find(raw, regions, branches);
        while (live is not null)
        {
            var predecessors = _predecessorFinder.Find(raw, regions, branches, live);
            var proven = branches.Count;
            foreach (var call in falseCalls.Keys.Order()) _prover.Prove(raw, indexes[call], bytes, predecessors, branches);
            if (branches.Count == proven) break;
            live = _liveFinder.Find(raw, regions, branches);
        }
        if (live is null || branches.Count == 0) return null;
        return new(live, falseCalls, branches.ToImmutableDictionary(),
            raw.Select((instruction, index) => (instruction.Offset,
                Next: index + 1 < raw.Length ? raw[index + 1].Offset : bytes.Length))
                .ToImmutableDictionary(item => item.Offset, item => item.Next));
    }
}
