// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace NetWasm.Compiler.Core.Types;

/// <summary>
/// An instantiation by the identities it is made from, compared by reference: a variant of an
/// argument, such as one with another stack kind, is another key.
/// </summary>
public readonly record struct TypeInstantiationKey(CliTypeIdentity GenericType, ImmutableArray<CliTypeIdentity> TypeArguments)
{
    public bool Equals(TypeInstantiationKey other)
    {
        if (!ReferenceEquals(GenericType, other.GenericType) || TypeArguments.Length != other.TypeArguments.Length) return false;
        for (var index = 0; index < TypeArguments.Length; index++)
        {
            if (!ReferenceEquals(TypeArguments[index], other.TypeArguments[index])) return false;
        }
        return true;
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(RuntimeHelpers.GetHashCode(GenericType));
        foreach (var argument in TypeArguments) hash.Add(RuntimeHelpers.GetHashCode(argument));
        return hash.ToHashCode();
    }
}
