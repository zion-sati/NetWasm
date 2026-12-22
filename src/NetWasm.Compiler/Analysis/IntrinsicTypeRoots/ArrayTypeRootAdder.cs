// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal sealed class ArrayTypeRootAdder : IArrayTypeRootAdder
{
    public void Add(CliTypeIdentity element, RuntimeIntrinsicDemands demands, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(roots);
        var array = CliTypeIdentity.SzArray(element);
        roots.RuntimeTypes.Add(element);
        roots.RuntimeTypes.Add(array);
        roots.AllocatedTypes.Add(array);
        if (demands.BoxArrayElements && element.IsValueType)
        {
            roots.AllocatedTypes.Add(element);
        }
    }
}
