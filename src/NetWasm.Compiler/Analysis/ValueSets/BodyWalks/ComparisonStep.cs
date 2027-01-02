// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A comparison gives 0 or 1, by the value it compares to a constant.
internal sealed class ComparisonStep(IComparedValueReader compared) : IValueFlowStep
{
    private readonly IComparedValueReader _compared = compared ?? throw new ArgumentNullException(nameof(compared));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned, CilOperation.CompareGreaterThanUnsigned,
            CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        walk.Push(_compared.Read(walk, instruction.Operation) is { } compared
            ? walk.After(compared.Slot, ValueTransform.Test(compared.Test))
            : walk.New(ValueSource.Constant(ValueSet.Booleans)));
        return true;
    }
}
