// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IAddressedVariableAccessMatcherResolver
{
    // The matcher of the variables of a stack kind, or null for a kind whose accesses through an address never fold.
    IAddressedVariableAccessMatcher? Resolve(CliValueKind kind);
}

// Each variable family's matcher by the stack kinds it takes; a second matcher for a kind, or one that takes none,
// fails when the folder is composed.
internal sealed class AddressedVariableAccessMatcherRegistry : IAddressedVariableAccessMatcherResolver
{
    private readonly FrozenDictionary<CliValueKind, IAddressedVariableAccessMatcher> _matchers;

    public AddressedVariableAccessMatcherRegistry(IEnumerable<IAddressedVariableAccessMatcher> matchers)
    {
        ArgumentNullException.ThrowIfNull(matchers);
        var registrations = new Dictionary<CliValueKind, IAddressedVariableAccessMatcher>();
        foreach (var matcher in matchers)
        {
            ArgumentNullException.ThrowIfNull(matcher);
            if (matcher.Kinds.IsDefaultOrEmpty)
            {
                throw new InvalidOperationException($"{matcher.GetType().Name} matches no stack kind.");
            }
            foreach (var kind in matcher.Kinds)
            {
                if (!registrations.TryAdd(kind, matcher))
                {
                    throw new InvalidOperationException($"Stack kind '{kind}' has more than one addressed variable access matcher.");
                }
            }
        }
        _matchers = registrations.ToFrozenDictionary();
    }

    public IAddressedVariableAccessMatcher? Resolve(CliValueKind kind) => _matchers.GetValueOrDefault(kind);
}
