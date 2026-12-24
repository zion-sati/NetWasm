// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ICounterUpdateParser
{
    // `ldloc counter; ldc.i4 c [conv.i]; op; stloc counter` ending at store, with nothing branching into it after its load.
    (int Load, int Store, int Step)? Parse(ByRefLoop loop, int counter, int store, CilOperation operation);
}
