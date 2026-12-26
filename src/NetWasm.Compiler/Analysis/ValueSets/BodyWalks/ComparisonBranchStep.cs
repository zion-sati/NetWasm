// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A branch that compares two values.
internal sealed class ComparisonBranchStep(IComparedValueReader compared) : IValueFlowStep
{
    private readonly IComparedValueReader _compared = compared ?? throw new ArgumentNullException(nameof(compared));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual, CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanUnsigned,
            CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned, CilOperation.BranchIfLessThanSigned,
            CilOperation.BranchIfLessThanUnsigned, CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualUnsigned];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        walk.Parts.Tested = _compared.Read(walk, instruction.Operation);
        return true;
    }
}
