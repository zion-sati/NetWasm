// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface ILoopEntryReadAdder
{
    // The plan of the same method with reads added ahead of loops where that spares the loops theirs; the plan itself
    // where there are none.
    FieldLoadPlan Add(FieldLoadPlan plan);
}
