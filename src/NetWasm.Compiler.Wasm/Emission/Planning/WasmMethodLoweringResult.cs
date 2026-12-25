// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed record WasmMethodLoweringResult(
    ImmutableDictionary<EntityKey, StructuredMethod> Methods,
    ImmutableDictionary<string, StructuredMethod> ConstructedMethods)
{
    public StructuredMethod Of(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.IsConstructed ? ConstructedMethods[method.CanonicalName] : Methods[method.Definition.Key];
    }
}
