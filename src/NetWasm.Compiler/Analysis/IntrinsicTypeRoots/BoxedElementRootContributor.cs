// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// Array.GetValue boxes an element of any array of a value type the program reaches, a Nullable<T>'s as its T.
internal sealed class BoxedElementRootContributor(INullableTypeResolver nullableTypes) : IIntrinsicRootContributor
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        if (!sources.Demands.BoxArrayElements) return;
        foreach (var array in sources.Types.Where(type => type.Shape is CliTypeShape.SzArray or CliTypeShape.Array))
        {
            var element = _nullableTypes.Resolve(array.ElementType!) ?? array.ElementType!;
            if (!element.IsValueType || element.Shape is CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer)
            {
                continue;
            }
            roots.RuntimeTypes.Add(element);
            roots.AllocatedTypes.Add(element);
        }
    }
}
