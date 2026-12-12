// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Splitting;

/// <summary>A piece's methods: by definition, and generic instances by canonical name.</summary>
internal sealed record CodeSplittingPiecePlan(
    string Name,
    ImmutableArray<EntityKey> Roots,
    ImmutableHashSet<EntityKey> Methods,
    ImmutableHashSet<string> ConstructedMethods);

internal sealed record CodeSplittingPartition(ImmutableArray<CodeSplittingPiecePlan> Pieces, EntityKey? NotLoaded)
{
    public static CodeSplittingPartition Empty { get; } = new([], null);
}

/// <summary>The core library's splitting API as one compile sees it, with the program's methods by key.</summary>
/// <param name="Loads">The LazyModule.LoadAsync overloads.</param>
/// <param name="Library">Every LazyModule and LazyModuleHost method.</param>
/// <param name="NotLoaded">LazyModuleHost.NotLoaded, or default when the core library has none.</param>
/// <param name="Unknown">LazyModuleHost.Unknown, or default when the core library has none.</param>
internal sealed record CodeSplittingApi(
    IReadOnlyDictionary<EntityKey, MethodDefinitionModel> Methods,
    IReadOnlySet<EntityKey> Loads,
    IReadOnlySet<EntityKey> Library,
    EntityKey NotLoaded,
    EntityKey Unknown);

internal interface ICodeSplittingPartitioner
{
    CodeSplittingPartition Partition(
        MetadataCompilationSnapshot metadata, CompilationPreparation preparation, ReachableProgram program);
}

/// <summary>
/// Decides which methods move into which lazily loaded piece (docs/code-splitting.md): finds the core library's splitting
/// API, then the pieces' roots in the program's split calls (<see cref="ICodeSplittingRootFinder"/>), then plans what
/// each piece takes (<see cref="ICodeSplittingPlanner"/>).
/// </summary>
internal sealed class CodeSplittingPartitioner(
    ICodeSplittingRootFinder rootFinder,
    ICodeSplittingPlanner planner) : ICodeSplittingPartitioner
{
    public const string FeatureSwitch = "NetWasm.Splitting.IsSupported";
    public CodeSplittingPartition Partition(
        MetadataCompilationSnapshot metadata, CompilationPreparation preparation, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(program);
        var methods = metadata.Methods.ToDictionary(method => method.Key);
        var lazyModule = FindType(metadata, CodeSplittingLibrary.LazyModule);
        var lazyHost = FindType(metadata, CodeSplittingLibrary.LazyModuleHost);
        if (lazyModule is null || lazyHost is null) return CodeSplittingPartition.Empty;
        var api = new CodeSplittingApi(
            methods,
            lazyModule.Methods.Where(key => methods.TryGetValue(key, out var method) && method.Name == CodeSplittingLibrary.LoadAsync)
                .ToHashSet(),
            lazyModule.Methods.Concat(lazyHost.Methods).ToHashSet(),
            lazyHost.Methods.FirstOrDefault(key => methods[key].Name == CodeSplittingLibrary.NotLoaded),
            lazyHost.Methods.FirstOrDefault(key => methods[key].Name == CodeSplittingLibrary.Unknown));
        var roots = rootFinder.Find(metadata, program, api);
        if (roots.Count == 0) return new CodeSplittingPartition([], api.NotLoaded == default ? null : api.NotLoaded);
        return planner.Plan(metadata, preparation, program, api, roots);
    }

    private static TypeDefinitionModel? FindType(MetadataCompilationSnapshot metadata, string name) =>
        metadata.Types.FirstOrDefault(type => type.Namespace == CodeSplittingLibrary.Namespace && type.Name == name);
}
