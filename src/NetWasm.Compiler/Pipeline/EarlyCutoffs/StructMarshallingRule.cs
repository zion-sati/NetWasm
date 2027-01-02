// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Marshal.StructureToPtr and its like take a boxed struct, and an object of a class with a layout. None of a generic type.
internal sealed class StructMarshallingRule : IListedTypeRule
{
    public UnitTypeCaseReason Reason => UnitTypeCaseReason.StructMarshalling;

    // The program has no description of the type's fields for native code.
    public string? Obstacle => "the marshalling of structs lists those it can marshal";

    public bool Lists(ListedType type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Identity.Shape == CliTypeShape.Named && type.Definition is { IsByRefLike: false } definition &&
            (definition.IsValueType || definition.LayoutKind != CliTypeLayoutKind.Auto);
    }
}
