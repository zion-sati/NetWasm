// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>Numbers the symbols of a program that starts by itself, in their order.</summary>
internal sealed class StartingStackTraceTableBuilder : IStackTraceTableBuilder
{
    public StackTraceSymbolTable Build(IReadOnlyList<(EntityKey Method, string Name)> directMethods,
        IReadOnlyList<StackTraceConstructedMethod> constructedMethods,
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sourceLocations) =>
        StackTraceSymbolTable.Build(directMethods, constructedMethods, sourceLocations);
}
