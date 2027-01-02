// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Results;

// A function no symbol names has its own name, numbered where several share it: their order repeats from compile to compile.
internal sealed class ModulePartsReader(IWasmFunctionSymbolBuilder symbols) : IModulePartsReader
{
    private readonly IWasmFunctionSymbolBuilder _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public ModuleParts Read(WasmModulePlan plan, ModuleDataPlan data, IReadOnlyList<WasmFunctionImport> imports,
        IReadOnlyList<WasmFunctionDefinition> functions)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(imports);
        ArgumentNullException.ThrowIfNull(functions);
        var named = _symbols.Build(plan, data, imports).ByIndex;
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        return new(imports.Select(static import => import.Name).Concat(functions.Select(static function => function.Name))
            .Select((name, index) => KeyValuePair.Create(named.TryGetValue((uint)index, out var symbol) ? symbol : Numbered(name), index))
            .ToImmutableDictionary(StringComparer.Ordinal), data.DataSegments, data.Placements, data.NextAddress)
        {
            StartFunctions = Defined(RuntimeInitializerFunctionAppender.IsStartFunction),
            AddedTypeObjectFunctions = Defined(RuntimeInitializerFunctionAppender.RegistersAddedTypeObjects),
            EntryFunctions = Defined(static name =>
                RuntimeFunctionAppender.IsProcessEntry(name) || RuntimeInitializerFunctionAppender.RunsModuleInitializers(name)),
            RuntimeDispatchers = Defined(static name => name is RuntimeAbi.ManagedFilterDispatcher or RuntimeAbi.ManagedFinalizerDispatcher),
            Filters = data.Filters,
            StackTraces = plan.StackTraceMethods.Symbols.IsEmpty ? null : plan.StackTraceMethods.Numbers ?? Numbers(plan.StackTraceMethods),
        };

        ImmutableHashSet<int> Defined(Func<string, bool> isNamed) =>
            [.. functions.Index().Where(function => isNamed(function.Item.Name)).Select(function => imports.Count + function.Index)];

        string Numbered(string name)
        {
            used[name] = used.GetValueOrDefault(name) + 1;
            return string.Create(CultureInfo.InvariantCulture, $"generated:{name}#{used[name]}");
        }
    }

    private static StackTraceNumbers Numbers(StackTraceMethodPlan plan) => new(
        plan.Symbols.ToImmutableDictionary(static symbol => symbol.Id, static symbol => symbol.Name),
        plan.DirectMethodIds.ToImmutableDictionary(),
        plan.ConstructedMethodIds.ToImmutableDictionary(StringComparer.Ordinal),
        plan.LocationSymbols.ToImmutableDictionary(static method => method.Key,
            static method => new EditedMethodSymbols(method.Key, method.Value, [], [])));
}
