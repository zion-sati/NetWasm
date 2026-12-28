// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.MethodLookups;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An override or an interface's implementation takes calls made elsewhere, a static constructor runs before its type's
// first use, an export is a host's to call, and a lookup of its name finds it.
internal sealed class AddedMethodObstacleFinder(IAddedDefinitionReader definitions, INamedMemberLookupFinder lookups) : IAddedDefinitionObstacleFinder
{
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly INamedMemberLookupFinder _lookups = lookups ?? throw new ArgumentNullException(nameof(lookups));

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var added = _definitions.Read(request.Inputs.Changes, HandleKind.MethodDefinition).Select(metadata.Methods.GetMethod).ToArray();
        if (added.Length == 0) return null;
        if (added.FirstOrDefault(static method => method is { IsVirtual: true } or { Name: ".cctor" } or
            { JSExport: not null } or { WitExport: not null } or { NativeCallback: not null }) is { } entered)
        {
            return $"{metadata.Symbols.Format(entered)} is new, and more than the calls that name it run it";
        }
        // Only a hot-reload build takes an added method here, and it inlines nothing.
        var names = added.Select(static method => method.Name).ToHashSet(StringComparer.Ordinal);
        return _lookups.Find(request.Metadata.Assemblies, new(MemberLookup.Method, names)) is { } asking
            ? $"{metadata.Symbols.Format(added[0])} is new, and {asking.Name} may look a method up by a name an edit adds"
            : null;
    }
}
