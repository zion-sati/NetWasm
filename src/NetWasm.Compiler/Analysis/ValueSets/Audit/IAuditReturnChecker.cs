// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

internal interface IAuditReturnChecker
{
    // The body, failing where it returns if a stop was hit before.
    CilMethodBody Check(CilMethodBody body);
}
