// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// isinst gives what it was given or null, and null for null: where `node is Leaf leaf` found a leaf, node is not null either.
internal sealed class TypeTestStep(ICarriedSlotClassifier carried) : IValueFlowStep
{
    private readonly ICarriedSlotClassifier _carried = carried ?? throw new ArgumentNullException(nameof(carried));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.IsInstance];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (!_carried.Classify(CliValueKind.ManagedReference)) return false;
        var tested = walk.Top;
        walk.Join(instruction, new ValueEdge(walk.Take(), default), new ValueEdge(ValueSource.Constant(ValueSet.Zero), default));
        walk.Push(walk.Pop() with { Answered = new(tested, WhenNull: 0) });
        return true;
    }
}
