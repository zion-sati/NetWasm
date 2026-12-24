// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

// The order of CoreCLR's interface map, which decides between two interfaces that variance converts to the one called.
internal sealed class InterfaceMapReader(
    IImplementedInterfaceResolver implementedInterfaces,
    IBaseTypeResolver baseTypes) : IInterfaceMapReader
{
    private readonly IImplementedInterfaceResolver _implementedInterfaces =
        implementedInterfaces ?? throw new ArgumentNullException(nameof(implementedInterfaces));
    private readonly IBaseTypeResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly ConcurrentDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> _maps = [];

    public ImmutableArray<CliTypeIdentity> Read(CliTypeIdentity type)
    {
        if (_maps.TryGetValue(type, out var known))
            return known;
        var map = _baseTypes.Resolve(type) is { } baseType ? new List<CliTypeIdentity>(Read(baseType)) : [];
        // An array's own interfaces are not declared (SZArrayHelper).
        if (type.Shape is not (CliTypeShape.SzArray or CliTypeShape.Array))
            Add(type, map, [.. map]);
        return _maps.GetOrAdd(type, [.. map]);
    }

    private void Add(CliTypeIdentity type, List<CliTypeIdentity> map, HashSet<CliTypeIdentity> seen)
    {
        foreach (var implemented in _implementedInterfaces.GetInterfaces(type))
        {
            if (seen.Add(implemented))
            {
                map.Add(implemented);
                Add(implemented, map, seen);
            }
        }
    }
}
