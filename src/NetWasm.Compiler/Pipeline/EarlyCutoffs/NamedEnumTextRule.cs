// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Code names no type that comes later.
internal sealed class NamedEnumTextRule : IListedTypeRule
{
    public UnitTypeCaseReason Reason => UnitTypeCaseReason.NamedEnumText;

    public bool Lists(ListedType type, ProgramMetadataServices metadata) => false;
}
