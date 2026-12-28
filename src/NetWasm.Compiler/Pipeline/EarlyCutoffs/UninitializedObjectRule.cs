// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// GetUninitializedObject makes an object of any class that can have one. An edit that asks for the Type of a struct it adds is compiled
// whole (AddedStructObstacleFinder).
internal sealed class UninitializedObjectRule : IListedTypeRule
{
    public UnitTypeCaseReason Reason => UnitTypeCaseReason.UninitializedObjects;

    public bool Lists(TypeDefinitionModel type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type is { IsAbstract: false, IsValueType: false };
    }
}
