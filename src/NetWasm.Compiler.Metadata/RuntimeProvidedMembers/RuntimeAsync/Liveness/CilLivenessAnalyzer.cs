// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Per variable, a walk backward from the instructions that read it, stopping where it is written: the cost is each
// variable's live range, not the method's instructions times its variables.
internal sealed class CilLivenessAnalyzer : ICilLivenessAnalyzer
{
    private readonly IFlowPredecessorFinder _predecessors;
    private readonly IVariableTouchReader _touches;
    private readonly IExposedReadFinder _reads;
    private readonly ILiveRangeMarker _ranges;

    public CilLivenessAnalyzer(IFlowPredecessorFinder predecessors, IVariableTouchReader touches, IExposedReadFinder reads,
        ILiveRangeMarker ranges)
    {
        _predecessors = predecessors ?? throw new ArgumentNullException(nameof(predecessors));
        _touches = touches ?? throw new ArgumentNullException(nameof(touches));
        _reads = reads ?? throw new ArgumentNullException(nameof(reads));
        _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    }

    public CilLiveness Analyze(CilMethodBody body, CilAddressUses addresses, IReadOnlyCollection<int>? recordedOffsets)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(addresses);
        var instructions = body.Instructions;
        var locals = body.Locals.Length;
        var positions = new Dictionary<int, int>(instructions.Length);
        for (var position = 0; position < instructions.Length; position++) positions[instructions[position].Offset] = position;
        var liveAfter = new Dictionary<int, HashSet<int>>();
        foreach (var offset in recordedOffsets ?? positions.Keys)
        {
            if (positions.TryGetValue(offset, out var position)) liveAfter[position] = [];
        }
        var touches = _touches.Read(body, addresses);
        // A variable exposed through its address is live everywhere, so its range is not walked.
        var reads = _reads.Find(touches).Where(read => read.Key < locals
            ? !addresses.ExposedLocals[read.Key]
            : !addresses.ExposedArguments[read.Key - locals]);
        _ranges.Mark(_predecessors.Find(body, positions), touches, reads, liveAfter);
        return new(positions, addresses.ExposedLocals, addresses.ExposedArguments, locals, liveAfter);
    }
}
