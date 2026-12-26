// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface ILoopFieldMethodReader
{
    // The method's facts, or null where none of the loops takes the address of a struct local.
    LoopFieldMethod? Read(CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<RoslynLoop> loops);
}
