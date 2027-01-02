// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

internal interface IAuditMethodFinder
{
    // CoreLib's method of the audit's that an audited program calls.
    MethodInstanceModel Find();
}
