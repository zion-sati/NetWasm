// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendedTypeEncoder
{
    // The types with all their layouts, those of the values their fields hold too, as the ledger of the edits keeps them.
    ImmutableArray<AppendedType> Encode(AddedTypeLayouts layouts, ProgramNumbers numbers);
}
