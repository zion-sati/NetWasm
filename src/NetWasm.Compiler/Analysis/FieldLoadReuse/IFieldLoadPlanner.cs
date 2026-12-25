// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IFieldLoadPlanner
{
    // What the body reads, stores and can reuse.
    FieldLoadPlan Plan(CilMethodBody body);
}
