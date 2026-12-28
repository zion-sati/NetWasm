// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public sealed class ExactElementTypeProver(ISoleRuntimeTypeClassifier soleTypes) : IExactElementTypeProver
{
    private readonly ISoleRuntimeTypeClassifier _soleTypes = soleTypes ?? throw new ArgumentNullException(nameof(soleTypes));

    public bool Prove(CliTypeIdentity type, Dictionary<CliTypeIdentity, bool> soleElements)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(soleElements);
        if (type is not { Shape: CliTypeShape.SzArray, ElementType: { IsValueType: false, ContainsGenericParameters: false } element })
        {
            return false;
        }
        if (!soleElements.TryGetValue(element, out var exact))
        {
            exact = _soleTypes.IsSole(element);
            soleElements.Add(element, exact);
        }
        return exact;
    }
}
