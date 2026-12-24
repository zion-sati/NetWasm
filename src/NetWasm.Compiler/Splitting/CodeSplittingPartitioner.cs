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
    ImmutableHashSet<EntityKey> Methods,
    ImmutableHashSet<string> ConstructedMethods);

/// <summary>The pieces, and what their stand-ins call while a piece is not loaded.</summary>
/// <param name="NotLoaded">LazyModuleHost.NotLoaded (default in <see cref="Empty"/>, which has no pieces).</param>
internal sealed record CodeSplittingPartition(ImmutableArray<CodeSplittingPiecePlan> Pieces, EntityKey NotLoaded)
{
    public static CodeSplittingPartition Empty { get; } = new([], default);
}

/// <summary>The core library's splitting API as one compile sees it, with the program's methods by key.</summary>
/// <param name="Loads">The LazyModule.LoadAsync overloads.</param>
/// <param name="Library">Every LazyModule and LazyModuleHost method.</param>
/// <param name="NotLoaded">LazyModuleHost.NotLoaded, which a piece's stand-ins call while it is not loaded.</param>
/// <param name="Unknown">LazyModuleHost.Unknown, which each piece's analysis puts in place of its lambdas.</param>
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
    ITypeFinderFactory typeFinders,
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
        var types = typeFinders.Create(metadata);
        var lazyModule = types.FindType($"{CodeSplittingLibrary.Namespace}.{CodeSplittingLibrary.LazyModule}", "code splitting");
        var lazyHost = types.FindType($"{CodeSplittingLibrary.Namespace}.{CodeSplittingLibrary.LazyModuleHost}", "code splitting");
        EntityKey HostMember(string name) => lazyHost.Methods.Select(key => methods[key]).ContractMember(
            candidate => candidate.Name == name, $"{CodeSplittingLibrary.Namespace}.{CodeSplittingLibrary.LazyModuleHost}",
            name).Key;
        var api = new CodeSplittingApi(
            methods,
            lazyModule.Methods.Where(key => methods[key].Name == CodeSplittingLibrary.LoadAsync).ToHashSet(),
            lazyModule.Methods.Concat(lazyHost.Methods).ToHashSet(),
            HostMember(CodeSplittingLibrary.NotLoaded),
            HostMember(CodeSplittingLibrary.Unknown));
        var roots = rootFinder.Find(metadata, program, api);
        if (roots.Count == 0) return new CodeSplittingPartition([], api.NotLoaded);
        return planner.Plan(metadata, preparation, program, api, roots);
    }
}
