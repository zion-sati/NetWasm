// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// An object of such a type answers what the program's code answers for any other object. In a program that makes none the code
/// asks no object, and only a whole compile writes it again.
/// </summary>
internal sealed class SelfAnsweringTypeObstacleFinder(
    IMetadataIdentityBaseTypeResolverFactory bases,
    IImplementedInterfaceResolverFactory interfaces,
    ITypeIdentityResolverFactory identities) : IAddedTypeObstacleFinder
{
    private static readonly Dictionary<string, string> s_answers = new(StringComparer.Ordinal)
    {
        ["System.Runtime.InteropServices.IDynamicInterfaceCastable"] = "casts",
        ["System.Reflection.Assembly"] = "queries of an assembly's attributes",
    };

    private readonly IMetadataIdentityBaseTypeResolverFactory _bases = bases ?? throw new ArgumentNullException(nameof(bases));
    private readonly IImplementedInterfaceResolverFactory _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public string? Find(TypeDefinitionModel type, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var identity = _identities.Create(request.Metadata).GetTypeIdentity(type.Key);
        var (bases, interfaces) = (_bases.Create(request.Metadata), _interfaces.Create(request.Metadata));
        return WithBases(identity, bases).SelectMany(current => interfaces.GetInterfaces(current).Prepend(current))
            .Select(answering => s_answers.GetValueOrDefault(metadata.TypeDefinitions.ResolveTypeIdentity(answering).FullName))
            .FirstOrDefault(static answer => answer is not null) is { } answer
            ? $"{identity} is new and answers {answer} itself"
            : null;
    }

    private static IEnumerable<CliTypeIdentity> WithBases(CliTypeIdentity type, IMetadataIdentityBaseTypeResolver bases)
    {
        for (var current = type; current is not null; current = bases.GetBaseType(current)) yield return current;
    }
}
