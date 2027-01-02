// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The code lists the enums too (EnumTypeRule), and for one more of them it is written again already.
internal sealed class EnumTableRule : IListedTypeRule
{
    public UnitTypeCaseReason Reason => UnitTypeCaseReason.EnumTables;

    public bool Lists(ListedType type, ProgramMetadataServices metadata) => false;
}
