// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NamedLocals;

internal interface ILocalRenumberer
{
    // The body with each local it names at its new index, and only the locals the slots keep.
    CilMethodBody Renumber(CilMethodBody body, LocalSlots slots);
}
