// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal sealed class InstantiationGrowthDetector : IInstantiationGrowthDetector
{
    // The inliner asks from many methods at once.
    private readonly ConcurrentDictionary<CliTypeIdentity, int> _sizes = new();

    // Larger, and built from the earlier instantiation, in the parameters the method's code names: an argument
    // properly contains the earlier argument in its position (Box<T> to Box<Box<T>>), or rebuilds the same generic
    // type around a generic or array part of it (PLINQ's Join builds ConcatKey<Pair<A, B>, C> from ConcatKey<A, B>).
    // Two instantiations of different generic types that share a part (the state machines of two async methods
    // over List<int>) are not one built from the other.
    public bool Detect(
        ImmutableArray<CliTypeIdentity> arguments,
        ImmutableArray<CliTypeIdentity> previous,
        ImmutableArray<bool>? named)
    {
        bool Counts(int index) => named is not { } positions || positions.ElementAtOrDefault(index);

        var size = 0;
        var previousSize = 0;
        for (var index = 0; index < arguments.Length; index++)
        {
            size += Counts(index) ? Size(arguments[index]) : 0;
        }
        for (var index = 0; index < previous.Length; index++)
        {
            previousSize += Counts(index) ? Size(previous[index]) : 0;
        }
        if (size <= previousSize)
        {
            return false;
        }
        for (var index = 0; index < arguments.Length && index < previous.Length; index++)
        {
            if (Counts(index) && !arguments[index].Equals(previous[index]) && Contains(arguments[index], previous[index]))
            {
                return true;
            }
        }
        for (var index = 0; index < arguments.Length && index < previous.Length; index++)
        {
            if (Counts(index) && SameGenericType(arguments[index], previous[index]))
            {
                var parts = new HashSet<CliTypeIdentity>();
                foreach (var child in previous[index].Components)
                {
                    AddParts(parts, child);
                }
                if (arguments[index].Components.Any(child => SharesPart(child, parts)))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool SameGenericType(CliTypeIdentity type, CliTypeIdentity other) =>
        type.Shape == CliTypeShape.GenericInstantiation && other.Shape == CliTypeShape.GenericInstantiation &&
        type.ElementType!.Equals(other.ElementType) ||
        type.Shape is CliTypeShape.SzArray or CliTypeShape.Array && type.Shape == other.Shape;

    private void AddParts(HashSet<CliTypeIdentity> parts, CliTypeIdentity type)
    {
        if (Size(type) > 1 && parts.Add(type))
        {
            foreach (var child in type.Components)
            {
                AddParts(parts, child);
            }
        }
    }

    private bool SharesPart(CliTypeIdentity type, HashSet<CliTypeIdentity> parts) =>
        Size(type) > 1 && (parts.Contains(type) || type.Components.Any(child => SharesPart(child, parts)));

    private bool Contains(CliTypeIdentity type, CliTypeIdentity part) =>
        Size(type) >= Size(part) && (type.Equals(part) || type.Shape switch
        {
            CliTypeShape.GenericInstantiation => type.TypeArguments.Any(argument => Contains(argument, part)),
            CliTypeShape.SzArray or CliTypeShape.Array or CliTypeShape.ManagedByReference or
                CliTypeShape.UnmanagedPointer or CliTypeShape.Modified => Contains(type.ElementType!, part),
            _ => false,
        });

    // The number of nodes in a type's tree: a generic instantiation counts itself and its arguments.
    private int Size(CliTypeIdentity type)
    {
        if (_sizes.TryGetValue(type, out var size))
        {
            return size;
        }
        size = 1 + type.Shape switch
        {
            CliTypeShape.GenericInstantiation => type.TypeArguments.Sum(Size),
            CliTypeShape.SzArray or CliTypeShape.Array or CliTypeShape.ManagedByReference or
                CliTypeShape.UnmanagedPointer or CliTypeShape.Modified => Size(type.ElementType!),
            _ => 0,
        };
        _sizes[type] = size;
        return size;
    }
}
