// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;

namespace NetWasm.Compiler.Metadata;

// IL may enter a try other than by falling into it: a branch from outside it to its first
// instruction, and a catch's leave to any instruction of its own try (ECMA-335 III.3.46).
// Structured control flow enters a block only by falling into it, so each such try gets an entry
// point just before it, inside every block enclosing it, that falls into it, and outside branches
// to its first instruction go there. A catch's leave into its try stores the target's number in
// an entry local and leaves to the entry point; the try then begins with a dispatch that reads the
// local, resets it and branches to the target, or falls through when the local is 0, as it is on
// every other entry.
internal sealed class CilTryReentryLowerer(
    ITryReentryFinder reentries,
    IEnteredTryFinder enteredTries,
    ITryEntryPlanner planner,
    ITryEntryPlacer placer,
    IReenteredInstructionWriter instructionWriter,
    IReenteredRegionRemapper regionRemapper) : ICilTryReentryLowerer
{
    private readonly ITryReentryFinder _reentries = reentries ?? throw new ArgumentNullException(nameof(reentries));
    private readonly IEnteredTryFinder _enteredTries = enteredTries ?? throw new ArgumentNullException(nameof(enteredTries));
    private readonly ITryEntryPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly ITryEntryPlacer _placer = placer ?? throw new ArgumentNullException(nameof(placer));
    private readonly IReenteredInstructionWriter _instructionWriter = instructionWriter ?? throw new ArgumentNullException(nameof(instructionWriter));
    private readonly IReenteredRegionRemapper _regionRemapper = regionRemapper ?? throw new ArgumentNullException(nameof(regionRemapper));

    public LoweredTryReentryBody Lower(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilExceptionRegion> exceptionRegions,
        int localCount)
    {
        if (exceptionRegions.IsEmpty) return new(instructions, exceptionRegions, [], AdditionalMaxStack: 0);
        var reentries = _reentries.Find(instructions, exceptionRegions);
        var entered = _enteredTries.Find(instructions, exceptionRegions, reentries);
        if (entered.Count == 0) return new(instructions, exceptionRegions, [], AdditionalMaxStack: 0);
        var plan = _planner.Plan(entered, reentries, localCount);
        var placement = _placer.Place(instructions, plan, reentries);
        return new(
            _instructionWriter.Write(instructions, reentries, plan, placement),
            _regionRemapper.Remap(exceptionRegions, plan, placement),
            [.. plan.Locals.Select(_ => CliTypeIdentity.FromStackKind(CliValueKind.I4))],
            AdditionalMaxStack: plan.Locals.Count == 0 ? 0 : 2);
    }
}
