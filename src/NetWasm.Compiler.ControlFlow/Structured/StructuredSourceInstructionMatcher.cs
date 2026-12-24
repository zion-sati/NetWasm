// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredSourceInstructionMatcher(IStructuredSourceInstructionFinder finder) :
    IStructuredSourceInstructionMatcher
{
    private readonly IStructuredSourceInstructionFinder _finder =
        finder ?? throw new ArgumentNullException(nameof(finder));

    public void Match(CilInstruction instruction, StructuredSourceIndex index)
    {
        if (_finder.Find(instruction.Offset, index) != instruction)
        {
            throw new InvalidOperationException(
                "A structured block instruction does not match its source instruction.");
        }
    }
}
