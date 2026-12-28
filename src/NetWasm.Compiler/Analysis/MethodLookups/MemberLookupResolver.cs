// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// Resolves a lookup by the kind of member it looks for.
internal sealed class MemberLookupResolver(
    IMemberLookupResolver methods,
    IMemberLookupResolver properties,
    IMemberLookupResolver fields) : IMemberLookupResolver
{
    private readonly IMemberLookupResolver _methods = methods ??
        throw new ArgumentNullException(nameof(methods));
    private readonly IMemberLookupResolver _properties = properties ??
        throw new ArgumentNullException(nameof(properties));
    private readonly IMemberLookupResolver _fields = fields ??
        throw new ArgumentNullException(nameof(fields));

    public LookupAnswer Resolve(CliTypeIdentity runtimeType, MemberLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        var resolver = lookup.Kind switch
        {
            MemberLookupKind.Field => _fields,
            MemberLookupKind.Property => _properties,
            _ => _methods,
        };
        return resolver.Resolve(runtimeType, lookup);
    }
}
