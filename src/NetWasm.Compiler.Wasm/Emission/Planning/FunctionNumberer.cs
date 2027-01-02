// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// A function the running program has keeps its index, which its delegates and function pointers hold; the others follow in
// the module's order.
internal sealed class FunctionNumberer(IWasmFunctionSymbolBuilder symbols) : IFunctionNumberer
{
    private readonly IWasmFunctionSymbolBuilder _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public ImmutableDictionary<int, int> Number(WasmModulePlan plan, ModuleDataPlan data, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(numbers);
        if (numbers.Functions.IsEmpty) return ImmutableDictionary<int, int>.Empty;
        var next = numbers.NextFunction;
        return _symbols.Build(plan, data, []).ByIndex.OrderBy(static function => function.Key).ToImmutableDictionary(
            static function => (int)function.Key,
            function => numbers.Functions.TryGetValue(function.Value, out var running) ? running : next++);
    }
}
