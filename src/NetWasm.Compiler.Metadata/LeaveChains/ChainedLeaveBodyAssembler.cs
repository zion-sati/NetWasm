// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class ChainedLeaveBodyAssembler : IChainedLeaveBodyAssembler
{
    private readonly IAddedLeavePlacer _placer;
    private readonly IChainedInstructionWriter _instructions;
    private readonly IChainedRegionRemapper _regions;

    public ChainedLeaveBodyAssembler(IAddedLeavePlacer placer, IChainedInstructionWriter instructions, IChainedRegionRemapper regions)
    {
        _placer = placer ?? throw new ArgumentNullException(nameof(placer));
        _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
        _regions = regions ?? throw new ArgumentNullException(nameof(regions));
    }

    public ChainedLeaveBody Assemble(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions, ChainPlan plan)
    {
        var placement = _placer.Place(instructions, plan);
        return new ChainedLeaveBody(
            _instructions.Write(instructions, plan, placement),
            _regions.Remap(regions, plan, placement),
            Changed: true);
    }
}
