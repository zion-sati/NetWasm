// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A class, a struct or an interface, an instantiation too, whatever it derives from, overrides or implements: the code with
/// cases for types is written again (IConcernedCodeFinder) and its entry lists what it converts to (IAddedTypeRelationReader).
/// The kinds left need more than that.
/// </summary>
internal sealed class AddedTypeObstacleFinder(IFinalizerResolverFactory finalizers) : IAddedTypeObstacleFinder
{
    private static readonly FrozenSet<string> s_ofArrays = new[]
    {
        "System.Collections.Generic.IEnumerable`1", "System.Collections.Generic.ICollection`1", "System.Collections.Generic.IList`1",
        "System.Collections.Generic.IReadOnlyCollection`1", "System.Collections.Generic.IReadOnlyList`1",
    }.ToFrozenSet(StringComparer.Ordinal);

    private readonly IFinalizerResolverFactory _finalizers = finalizers ?? throw new ArgumentNullException(nameof(finalizers));

    public string? Find(CliTypeIdentity type, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        if (type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation)) return $"{type} is new and is an array or a pointer";
        var definition = metadata.TypeDefinitions.ResolveTypeIdentity(type);
        var reason = definition switch
        {
            { GenericArity: > 0 } when type.Shape == CliTypeShape.Named => "is a generic type, which the program can ask for",
            { IsEnum: true } => "is an enum",
            { IsDelegate: true } => "is a delegate",
            { IsByRefLike: true } => "is a ref struct",
            // Every array of the program converts to one.
            { IsInterface: true } when s_ofArrays.Contains(definition.FullName) => "is an interface that arrays have",
            _ when type.Shape == CliTypeShape.GenericInstantiation && HasStaticState(definition, metadata) => "has static fields or a static constructor",
            { IsValueType: false, IsInterface: false } when _finalizers.Create(request.Metadata, metadata).Resolve(type) is not null => "has a finalizer",
            // An assembly the program has no code of may have a module initializer, and is in none of the program's lists of assemblies.
            _ when !kept.Plans.Program.HasCodeOf(definition.Key.Assembly) => "is the first use of its assembly",
            _ => null,
        };
        return reason is null ? null : $"{type} is new and {reason}";
    }

    private static bool HasStaticState(TypeDefinitionModel type, ProgramMetadataServices metadata) =>
        type.FindStaticConstructor(metadata.Methods) is not null || type.Fields.Any(field => metadata.Fields.GetField(field) is { IsStatic: true, IsLiteral: false });
}
