// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Analysis.Attributes;

// What the reached program says about the Assembly objects it can hold at run time. CoreLib makes one Assembly per
// assembly index (RuntimeAssembly.FromIndex), and only from these: Type.Assembly on a type the program has at run time,
// Assembly.GetEntryAssembly() for the entry point's assembly, and Assembly.Load and AppDomain.GetAssemblies for every
// assembly the program lists. Each reads the assembly indexes through a table reader the inliner keeps
// (ReachabilityMarkers), so the flags here hold wherever the program can reach them.
// - HoldsAssemblies: some reader of assembly indexes is reached; without one the program holds no Assembly of CoreLib's.
// - TypeOf: for each assembly with a type the program has at run time, one such type (its comparand is
//   typeof(T).Assembly).
// - Entry: the entry point's assembly, where Assembly.GetEntryAssembly() is reached.
// - Listed: every assembly Assembly.Load and AppDomain.GetAssemblies can return, where they are reached.
// - OwnAssemblyClass: a class the program creates that derives from Assembly other than CoreLib's RuntimeAssembly, which
//   answers attribute queries itself.
internal sealed record RuntimeAssemblyFacts(
    bool HoldsAssemblies,
    ImmutableDictionary<AssemblyIdentity, CliTypeIdentity> TypeOf,
    AssemblyIdentity? Entry,
    ImmutableArray<AssemblyIdentity> Listed,
    CliTypeIdentity? OwnAssemblyClass)
{
    public static readonly RuntimeAssemblyFacts None = new(false,
        ImmutableDictionary<AssemblyIdentity, CliTypeIdentity>.Empty, null, [], null);

    // Every assembly whose Assembly object the program can hold, in name order.
    public IEnumerable<AssemblyIdentity> Assemblies => !HoldsAssemblies
        ? []
        : TypeOf.Keys.Concat(Entry is { } entry ? [entry] : []).Concat(Listed).Distinct()
            .OrderBy(assembly => assembly.Name, StringComparer.Ordinal);
}

internal interface IRuntimeAssemblyFactsReader
{
    // The facts of one reached program; the reducer reads them each round, as the program grows.
    RuntimeAssemblyFacts Read(ReachableProgram program);
}

// Reads RuntimeAssemblyFacts from a reached program: the run-time types' assemblies as the type table records them
// (RuntimeTypeAssemblyResolver), and the table readers ReachabilityMarkers keeps for Type.Assembly,
// GetEntryAssembly and the assembly list.
internal sealed class RuntimeAssemblyFactsReader(
    IRuntimeTypeAssemblyResolver assemblies,
    ITypeRelationshipClassifier relationships,
    CliTypeIdentity assemblyType,
    CliTypeIdentity runtimeAssemblyType,
    EntityKey entryAssemblyReader) : IRuntimeAssemblyFactsReader
{
    private readonly IRuntimeTypeAssemblyResolver _assemblies = assemblies ?? throw new ArgumentNullException(nameof(assemblies));

    public RuntimeAssemblyFacts Read(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var typeOf = ImmutableDictionary.CreateBuilder<AssemblyIdentity, CliTypeIdentity>();
        // A named type before an array or a pointer, then by name, so the comparand is stable from round to round. A type
        // with generic parameters has its owner's assembly, which only the owner's registration knows; the owner is a
        // run-time type too.
        foreach (var type in program.RuntimeTypes.Concat(program.AllocatedTypes)
            .Where(static type => !type.ContainsGenericParameters)
            .Distinct()
            .OrderBy(static type => type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation or
                CliTypeShape.Primitive ? 0 : 1)
            .ThenBy(static type => type.CanonicalName, StringComparer.Ordinal))
        {
            typeOf.TryAdd(_assemblies.Resolve(type), type);
        }
        var entry = program.EntryPoint is { } entryPoint && program.Methods.ContainsKey(entryAssemblyReader)
            ? entryPoint.DeclaringType.Assembly
            : (AssemblyIdentity?)null;
        // The assemblies the layout lists for Assembly.Load and AppDomain.GetAssemblies (RuntimeTypeTableBuilder).
        ImmutableArray<AssemblyIdentity> listed = program.RequiresAssemblyEnumeration
            ? [.. program.Methods.Keys.Select(key => key.Assembly).Concat(program.Types.Select(key => key.Assembly)).Distinct()]
            : [];
        // Only an allocated class can be a receiver; the first by name, so the report names the same one each build.
        var own = program.AllocatedTypes
            .Where(type => type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
                !type.Equals(runtimeAssemblyType) && relationships.Classify(type, assemblyType).IsAssignmentCompatible)
            .OrderBy(static type => type.CanonicalName, StringComparer.Ordinal)
            .FirstOrDefault();
        return new(program.RequiresAssemblies, typeOf.ToImmutable(), entry, listed, own);
    }
}
