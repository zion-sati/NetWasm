// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.MethodLookups;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A method that an edit took away and a later one brings back has its number still, so it is no added definition but a changed one.
// The program may have been compiled without it: then no export and no lookup of its name found it. The rest of what can reach a
// method without a call of it is in its type's shape, or a static constructor, which RunningMethodFinder never leaves out.
internal sealed class ReturnedMethodObstacleFinder(INamedMemberLookupFinder lookups) : IAddedDefinitionObstacleFinder
{
    private readonly INamedMemberLookupFinder _lookups = lookups ?? throw new ArgumentNullException(nameof(lookups));

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var returned = request.Inputs.Changes.Assemblies.SelectMany(assembly => assembly.ChangedBodies
            .Where(token => request.Inputs.Previous.Find(assembly.Name)?.Detail is { } last && !last.Bodies.ContainsKey(token))
            .Select(token => metadata.Methods.GetMethod(new(new AssemblyIdentity(assembly.Name), token)))).ToArray();
        if (returned.Length == 0) return null;
        if (returned.FirstOrDefault(static method => method.IsCalledByHost) is { } exported)
            return $"{metadata.Symbols.Format(exported)} is back, and a host can call it";
        return _lookups.Find(request.Metadata.Assemblies, new(MemberLookup.Method, returned.Select(static method => method.Name).ToHashSet(StringComparer.Ordinal))) is { } asking
            ? $"{metadata.Symbols.Format(returned[0])} is back, and {asking.Name} may look a method up by the name of one that is"
            : null;
    }
}
