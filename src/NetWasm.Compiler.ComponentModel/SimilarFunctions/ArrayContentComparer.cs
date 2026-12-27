// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// Arrays are equal when their elements are, bit for bit.
internal sealed class ArrayContentComparer<T> : IEqualityComparer<T[]>
    where T : unmanaged, IEquatable<T>
{
    public bool Equals(T[]? x, T[]? y) => x.AsSpan().SequenceEqual(y);

    public int GetHashCode([DisallowNull] T[] array)
    {
        var hash = new HashCode();
        hash.AddBytes(MemoryMarshal.AsBytes(array.AsSpan()));
        return hash.ToHashCode();
    }
}
