// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A class or a struct, whatever it derives from, overrides or implements: the code with cases for types is written again
/// (IConcernedCodeFinder) and its entry lists what it converts to (IAddedTypeRelationReader). The kinds left need more than that.
/// </summary>
internal sealed class AddedTypeObstacleFinder(IFinalizerResolverFactory finalizers, ITypeIdentityResolverFactory identities) : IAddedTypeObstacleFinder
{
    private readonly IFinalizerResolverFactory _finalizers = finalizers ?? throw new ArgumentNullException(nameof(finalizers));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public string? Find(TypeDefinitionModel type, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var identity = _identities.Create(request.Metadata).GetTypeIdentity(type.Key);
        var reason = type switch
        {
            { IsInterface: true } => "is an interface",
            { IsEnum: true } => "is an enum",
            { IsDelegate: true } => "is a delegate",
            { IsByRefLike: true } => "is a ref struct",
            { IsValueType: false } when _finalizers.Create(request.Metadata, metadata).Resolve(identity) is not null => "has a finalizer",
            // An assembly the program has no code of may have a module initializer, and is in none of the program's lists of assemblies.
            _ when !kept.Plans.Program.HasCodeOf(type.Key.Assembly) => "is the first use of its assembly",
            _ => null,
        };
        return reason is null ? null : $"{identity} is new and {reason}";
    }
}
