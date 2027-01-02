// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Layout;

/// <summary>
/// The types of a program that takes the place of a running one: each type that one has keeps its number, which its objects
/// hold, and the others follow in the order they were found. No range of ids then holds a type's descendants.
/// </summary>
internal sealed class AppendingTypeIdNumberer(ImmutableDictionary<string, TypeNumber> running) : ITypeIdNumberer
{
    private readonly ImmutableDictionary<string, TypeNumber> _running = running ?? throw new ArgumentNullException(nameof(running));

    public IReadOnlyDictionary<int, TypeNumber> Number(IReadOnlyCollection<NumberedType> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        var next = _running.Values.Select(static number => number.TypeId).DefaultIfEmpty(0).Max() + 1;
        var numbers = new Dictionary<int, TypeNumber>(types.Count);
        foreach (var type in types.OrderBy(static type => type.TypeId))
        {
            numbers.Add(type.TypeId, _running.TryGetValue(type.Name, out var number) ? number : new(next, next++));
        }
        return numbers;
    }
}
