// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NamedLocals;

internal interface INamedLocalFinder
{
    // The locals the body names, in their order, each at its place among them; the index of every other is -1.
    LocalSlots Find(CilMethodBody body);
}
