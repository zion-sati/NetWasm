// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal readonly record struct AssemblyIdentityAliases
{
    private readonly ImmutableDictionary<string, string>? _aliases;
    private readonly ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>? _typeForwarders;

    public AssemblyIdentityAliases(ImmutableDictionary<string, string> aliases,
        ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>? typeForwarders = null)
    {
        _aliases = aliases ?? throw new ArgumentNullException(nameof(aliases));
        _typeForwarders = typeForwarders;
    }

    public static AssemblyIdentityAliases Empty { get; } =
        new(ImmutableDictionary<string, string>.Empty);

    public bool HasTypeForwarders => _typeForwarders is { Count: > 0 };

    // The assemblies these name besides the program's own: each alias, and each assembly that forwards a type.
    public IEnumerable<string> AssemblyNames =>
        (_aliases?.Keys ?? []).Concat(_typeForwarders?.Keys.Select(key => key.Assembly.Name) ?? []);

    public AssemblyIdentity Canonicalize(AssemblyIdentity identity) =>
        _aliases?.TryGetValue(identity.Name, out var target) == true
            ? new AssemblyIdentity(target)
            : identity;

    public AssemblyIdentity Canonicalize(AssemblyIdentity identity, string fullName) =>
        _typeForwarders?.TryGetValue((identity, fullName), out var target) == true
            ? Canonicalize(target)
            : Canonicalize(identity);
}
