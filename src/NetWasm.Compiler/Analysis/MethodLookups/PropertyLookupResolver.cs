// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The properties of that name the flags find, as desktop's binder picks among them. Without index parameter types
// the properties must share one signature (the most derived hides the others), or the lookup is declined: desktop
// throws AmbiguousMatchException for them, or binds by assignability when a return type is given. With index
// parameter types the property whose index parameters are exactly those (and whose type is the return type, if
// given) wins, as the most specific match; where there is none, a property that merely accepts the types leaves the
// binder a choice, and the lookup is declined.
internal sealed class PropertyLookupResolver(
    ILookupTypeChainReader chains,
    IDeclaredPropertyReader properties,
    ILookupArgumentMatcher arguments) : IMemberLookupResolver
{
    private readonly ILookupTypeChainReader _chains = chains ??
        throw new ArgumentNullException(nameof(chains));
    private readonly IDeclaredPropertyReader _properties = properties ??
        throw new ArgumentNullException(nameof(properties));
    private readonly ILookupArgumentMatcher _arguments = arguments ??
        throw new ArgumentNullException(nameof(arguments));

    public LookupAnswer Resolve(CliTypeIdentity runtimeType, MemberLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(runtimeType);
        ArgumentNullException.ThrowIfNull(lookup);
        var visible = new List<LookupMember>();
        foreach (var type in _chains.Read(runtimeType))
        {
            visible.AddRange(_properties.Read(type, lookup).Where(member => !member.OwnTypeOnly || type.Equals(runtimeType)));
            if ((lookup.Flags & LookupFlags.DeclaredOnly) != 0)
            {
                break;
            }
        }
        if (visible.Count == 0)
        {
            return default;
        }
        if (lookup.Parameters.IsEmpty)
        {
            var first = visible[0];
            if (visible.Any(member => !member.MemberType.Equals(first.MemberType) ||
                !member.Index.SequenceEqual(first.Index)))
            {
                return LookupAnswer.Declined;
            }
            return lookup.ReturnType is { } required && !required.Equals(first.MemberType) ? default : new(first, false);
        }
        var exact = visible.FirstOrDefault(member => member.Index.SequenceEqual(lookup.Parameters) &&
            (lookup.ReturnType is null || lookup.ReturnType.Equals(member.MemberType)));
        if (exact is not null)
        {
            return new(exact, false);
        }
        return new(null, visible.Any(member => member.Index.Length == lookup.Parameters.Length &&
            member.Index.Zip(lookup.Parameters).All(pair => _arguments.Matches(pair.First, pair.Second)) &&
            (lookup.ReturnType is null || _arguments.Matches(member.MemberType, lookup.ReturnType))));
    }
}
