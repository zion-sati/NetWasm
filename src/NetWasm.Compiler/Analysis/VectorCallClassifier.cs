// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Vector128<T>, Vector64<T> and Vector<T> throw NotSupportedException for any other T.
internal sealed class VectorCallClassifier : IVectorCallClassifier
{
    public bool WorksOnSupportedElements(MethodDefinitionModel method, MethodInstanceModel? instance)
    {
        ArgumentNullException.ThrowIfNull(method);
        var vectors = instance is null ? CalledVectors.Of(method.Signature) : CalledVectors.Of(instance);
        return vectors.Length != 0 && vectors.All(CalledVectors.HasSupportedElement);
    }
}
