// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IFilledObjectFinder
{
    // The index of the instruction that made the object on top of the stack after `last`, or `last` where another may have.
    int Find(IReadOnlyList<CilInstruction> instructions, int last);
}
