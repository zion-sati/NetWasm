// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

internal interface ISwitchDecidedEntryFinder
{
    // The index of the first instruction the body runs besides nops and the branches the project's feature switches
    // decide; null for a body that has none.
    int? Find(CilMethodBody body);
}
