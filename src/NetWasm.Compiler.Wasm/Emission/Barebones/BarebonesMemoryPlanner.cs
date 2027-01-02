// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// A module that keeps nothing in memory has the smallest memory there is, which its host may still want to pass values in.
internal sealed class BarebonesMemoryPlanner(IWasmIndexOperandScanner operands) : IBarebonesMemoryPlanner
{
    private readonly IWasmIndexOperandScanner _operands = operands ?? throw new ArgumentNullException(nameof(operands));

    public WasmModuleMemory Plan(IReadOnlyList<WasmFunctionDefinition> functions, int staticDataEnd)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var usesStack = functions.Any(function =>
            _operands.Scan(function.Body).Any(static operand => operand.Space == WasmIndexSpace.Global));
        return usesStack || staticDataEnd > BarebonesMemory.StackSize
            ? new(BarebonesMemory.Pages(staticDataEnd), usesStack ? BarebonesMemory.StackSize : null)
            : new(1);
    }
}
