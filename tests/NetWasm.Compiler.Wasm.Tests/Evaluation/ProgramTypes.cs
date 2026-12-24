// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Tests.Evaluation;

// A program's constructed types, with the type id each has.
internal sealed class ProgramTypes(params (CliTypeIdentity Type, int TypeId)[] types) : ITypeDescriptorSource
{
    public ImmutableArray<TypeDescriptorLayout> TypeDescriptors => [];

    public ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors { get; } =
        [.. types.Select(type => new ConstructedTypeDescriptorLayout(type.Type, type.TypeId, 0, 16, [], null))];

    public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors => [];
}
