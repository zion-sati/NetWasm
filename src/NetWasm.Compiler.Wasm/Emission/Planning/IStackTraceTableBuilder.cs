// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IStackTraceTableBuilder
{
    // The symbols of the methods stack traces show, and of their lines.
    StackTraceSymbolTable Build(IReadOnlyList<(EntityKey Method, string Name)> directMethods,
        IReadOnlyList<StackTraceConstructedMethod> constructedMethods,
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sourceLocations);
}
