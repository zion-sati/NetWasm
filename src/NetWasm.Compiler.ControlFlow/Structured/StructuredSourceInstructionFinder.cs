// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredSourceInstructionFinder : IStructuredSourceInstructionFinder
{
    public CilInstruction Find(int offset, StructuredSourceIndex index) =>
        index.ByOffset.TryGetValue(offset, out var instruction)
            ? instruction
            : throw new InvalidOperationException(
                "A structured instruction is absent from the source instruction stream.");
}
