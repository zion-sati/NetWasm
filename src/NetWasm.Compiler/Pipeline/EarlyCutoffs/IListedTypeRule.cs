// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Says for one list of types in the program's code which added types belong in it.</summary>
internal interface IListedTypeRule
{
    UnitTypeCaseReason Reason { get; }

    // Why the code that has the list cannot be written again with one more type, or null when it can.
    string? Obstacle => null;

    bool Lists(TypeDefinitionModel type, ProgramMetadataServices metadata);
}
