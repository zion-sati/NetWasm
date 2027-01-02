// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// RunClassConstructor runs the one of the type it is given.
internal sealed class StaticConstructorRule : IListedTypeRule
{
    public UnitTypeCaseReason Reason => UnitTypeCaseReason.StaticConstructors;

    public bool Lists(ListedType type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(metadata);
        return type.Definition?.FindStaticConstructor(metadata.Methods) is not null;
    }
}
