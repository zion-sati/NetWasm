// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// The stop WithheldCodeCutter wrote where no object of a class was found: it is reached once running code makes one. Any other
// throw is left to the step for unknown values.
internal sealed class StopStep(IMembership<EntityKey> constructed) : IValueFlowStep
{
    private readonly IMembership<EntityKey> _constructed = constructed ?? throw new ArgumentNullException(nameof(constructed));

    public IReadOnlyList<CilOperation> Operations { get; } = [CilOperation.Throw];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (instruction.Operand is not CilOperand.NeverRuns { Unmade: { } unmade } || !_constructed.Contains(unmade)) return false;
        walk.Take();
        walk.Parts.EndPart(new(instruction.Offset, ValueGate.Made(unmade), LeavesValue: false) { Unmade = unmade });
        return true;
    }
}
