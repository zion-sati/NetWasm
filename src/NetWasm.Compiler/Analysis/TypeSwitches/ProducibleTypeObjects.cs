// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The types whose Type object a finished program can make: those it names one by one, by canonical name, and every
// instantiation of the definitions it looks one up of.
internal sealed class ProducibleTypeObjects
{
    private readonly ImmutableHashSet<string> _names;
    private readonly InstantiatedDefinitions _definitions = new();

    internal ProducibleTypeObjects(ImmutableHashSet<string> names, IEnumerable<CliTypeIdentity> definitions)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
        ArgumentNullException.ThrowIfNull(definitions);
        foreach (var definition in definitions) _definitions.Add(definition);
    }

    internal bool Contains(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _names.Contains(type.CanonicalName) || _definitions.Instantiates(type);
    }
}
