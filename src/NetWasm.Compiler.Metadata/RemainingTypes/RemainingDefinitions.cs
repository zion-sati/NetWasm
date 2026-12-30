// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RemainingTypes;

/// <summary>The types that edits took away from a compilation and that a running program may still have objects of.</summary>
/// <param name="Edited">The compilation without them.</param>
/// <param name="Sources">Their files, each with the tokens of those it has.</param>
internal sealed record RemainingDefinitions(MetadataCompilationSnapshot Edited, ImmutableArray<(ManagedAssembly File, ImmutableArray<int> Types)> Sources)
{
    public FrozenSet<EntityKey> Types { get; } = Sources.SelectMany(static source => source.Types.Select(type => source.File.Types[type].Key)).ToFrozenSet();
}
