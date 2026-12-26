// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface ICopiedLocalFinder
{
    // The locals whose every load reads a copy of another local that still holds the same value, or null.
    CopiedLocals? Find(CilMethodBody body);
}
