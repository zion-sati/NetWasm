// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>
/// Methods by token, then assembly, then name: an order that only the program's assemblies decide. The numbers come first
/// because they compare much faster than the names, which only the instances of one definition need.
/// </summary>
internal sealed class MethodInstanceComparer : IComparer<MethodInstanceModel>
{
    public static MethodInstanceComparer Instance { get; } = new();

    public int Compare(MethodInstanceModel? x, MethodInstanceModel? y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        var (first, second) = (x.Definition.Key, y.Definition.Key);
        return first.MetadataToken.CompareTo(second.MetadataToken) is not 0 and var byToken ? byToken :
            string.CompareOrdinal(first.Assembly.Name, second.Assembly.Name) is not 0 and var byAssembly ? byAssembly :
            string.CompareOrdinal(x.CanonicalName, y.CanonicalName);
    }
}
