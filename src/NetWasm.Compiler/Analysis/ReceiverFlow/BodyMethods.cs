// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal static class BodyMethods
{
    // The methods of the bodies the keys name, in the keys' order; a key without a body gives none.
    internal static IEnumerable<MethodInstanceModel> Of<TKey>(IReadOnlyDictionary<TKey, ManagedMethodBody> bodies, IEnumerable<TKey> keys)
    {
        foreach (var key in keys)
        {
            if (bodies.TryGetValue(key, out var body)) yield return body.Method;
        }
    }
}
