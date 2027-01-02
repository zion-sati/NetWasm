// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// What instructions of one family do with followed values.
internal interface IValueFlowStep
{
    IReadOnlyList<CilOperation> Operations { get; }

    // Does to the walk what the instruction does. False where it is one the step does not follow, with the walk unchanged.
    bool Apply(CilInstruction instruction, ValueWalk walk);
}
