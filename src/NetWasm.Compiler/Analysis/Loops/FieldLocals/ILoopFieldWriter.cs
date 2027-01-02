// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface ILoopFieldWriter
{
    // The body whose loops read each of their fields from a new local. Those come after the body's own, in the order of the fields.
    CilMethodBody Write(CilMethodBody body, IReadOnlyList<(RoslynLoop Loop, LoopField Field)> fields);
}
