// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class EmittedUnitRelocator(IFunctionIndexRelocator targets) : IEmittedUnitRelocator
{
    private readonly IFunctionIndexRelocator _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public void Relocate(CompiledUnitState units, ImmutableDictionary<int, int> functions)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(functions);
        var written = UnitFunctionIndices.Read(units.FunctionIndices);
        units.FunctionIndices = UnitFunctionIndices.Write(
            [.. written.Functions.Select(function => KeyValuePair.Create(function.Key, functions[function.Value]))], written.ImportedFunctions);
        units.Target = _targets.Relocate(units.Target!, functions);
    }
}
