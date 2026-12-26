// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// A method with code of its own: its definition, by its token in every compile since the last full one, and for an
/// instantiation of a generic method or of a method of a generic type its name.
/// </summary>
internal readonly record struct CompiledMethodKey(EntityKey Definition, string? Constructed = null) : IComparable<CompiledMethodKey>
{
    public static CompiledMethodKey Of(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return new(method.Definition.Key, method.IsConstructed ? method.CanonicalName : null);
    }

    public int CompareTo(CompiledMethodKey other) =>
        string.CompareOrdinal(Definition.Assembly.Name, other.Definition.Assembly.Name) is not 0 and var byAssembly ? byAssembly :
        Definition.MetadataToken.CompareTo(other.Definition.MetadataToken) is not 0 and var byToken ? byToken :
        string.CompareOrdinal(Constructed, other.Constructed);
}
