// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A type an edit adds, and how its objects lie in memory.
internal sealed record AddedType(TypeDefinitionModel Definition, CliTypeIdentity Identity, int BaseTypeId, ObjectLayout Layout)
{
    // The type it is nested in.
    public CliTypeIdentity? DeclaringType { get; init; }

    // The interfaces a test or a cast to finds it by, those of its base types included.
    public ImmutableArray<int> AssignableTypeIds { get; init; } = [];

    // Those that it or a base type declares, where the program can ask for them.
    public ImmutableArray<int> ImplementedInterfaceTypeIds { get; init; } = [];

    // A struct's value, which a boxed one holds.
    public RuntimeValueLayout? Value { get; init; }
}
