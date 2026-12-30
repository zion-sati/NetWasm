// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Metadata;

public sealed record MetadataCompilationSnapshot(
    ImmutableArray<ManagedAssembly> Assemblies,
    AssemblyIdentity EntryAssemblyIdentity,
    ImmutableArray<TypeDefinitionModel> Types,
    ImmutableArray<MethodDefinitionModel> Methods,
    ImmutableArray<MethodDefinitionModel> EntryAssemblyMethods,
    ImmutableDictionary<string, string>? ReferenceAssemblyAliases = null)
{
    /// <summary>Original declarations, isolated from executable types and methods.</summary>
    public ImmutableArray<ManagedAssembly> OriginalContractAssemblies { get; init; } = [];

    // Whether every assembly's definitions have their image's tokens and names, as a full compile's do.
    internal bool HasImageDefinitions => Assemblies.All(static assembly => assembly.Tokens.AreImages && assembly.Names.AreImages);

    // What the running program has of types that are gone; none in a compile of the whole program.
    internal RemainingTypes.RemainingDefinitions? Remaining { get; init; }

    /// <summary>The types that are gone and that a running program may still have objects of.</summary>
    public IReadOnlySet<EntityKey> RemainingTypes => Remaining?.Types ?? FrozenSet<EntityKey>.Empty;

    // Each compile has a snapshot of its own, where a loaded compiler keeps the assemblies from one to the next.
    internal MethodCodeLedger ReadMethods { get; init; } = new();

    internal DefinitionTokens EntryAssemblyTokens { get; init; } = DefinitionTokens.Image;

    // The calls whose method bodies call another method instead of the one they name (ICallReplacementResolver).
    public ImmutableDictionary<CallReplacementSite, EntityKey> CallReplacements { get; init; } =
        ImmutableDictionary<CallReplacementSite, EntityKey>.Empty;
}
