// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal sealed class BranchTargetRemapper(IInstructionOffsetResolver landings) : IBranchTargetRemapper
{
    private readonly IInstructionOffsetResolver _landings = landings ?? throw new ArgumentNullException(nameof(landings));

    public CilOperand Remap(CilOperand operand, IReadOnlyDictionary<int, int> offsets) => operand switch
    {
        CilOperand.BranchTarget target => new CilOperand.BranchTarget(_landings.Resolve(target.Offset, offsets)),
        _ => operand,
    };
}
