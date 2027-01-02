// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Attributes;

internal sealed record AttributeCilFragment(
    ImmutableArray<CilInstruction> Instructions,
    ImmutableArray<CliTypeIdentity> LocalTypes,
    int MaxStack)
{
    // What the answer took from the program by name: the members that an attribute's named arguments set, and a type's nullability annotations.
    public ImmutableArray<AskedMember> AskedMembers { get; init; } = [];
}
