// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

public sealed record ReachabilityRoots(
    ImmutableArray<EntityKey> Types,
    ImmutableArray<EntityKey> Fields,
    ImmutableArray<EntityKey> Methods)
{
    // Unlike retention-only Methods, these roots are entered through a generated
    // call boundary and therefore participate in static-call initialization.
    public ImmutableArray<EntityKey> InvokedMethods { get; init; } = [];

    // The types the running program a compile takes the place of may have instances of, and those it may have Type
    // objects of, and the methods its delegates may call; none for a program that starts by itself.
    public ImmutableArray<CliTypeIdentity> AllocatedTypes { get; init; } = [];
    public ImmutableArray<CliTypeIdentity> RuntimeTypes { get; init; } = [];
    public ImmutableArray<MethodInstanceModel> CallableMethods { get; init; } = [];

    public static ReachabilityRoots Empty { get; } = new([], [], []);
}
