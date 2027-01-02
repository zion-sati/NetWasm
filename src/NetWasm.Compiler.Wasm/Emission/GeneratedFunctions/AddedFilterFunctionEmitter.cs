// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class AddedFilterFunctionEmitter(IFilterFunctionSetAppender filters, IFilterDispatcherEmitter dispatcher) : IAddedFilterFunctionEmitter
{
    // What a module without a filter has as well.
    internal const string DispatcherSymbol = "generated:" + RuntimeAbi.ManagedFilterDispatcher + "#1";

    /// <summary>What a module that has the function of the filter with that number calls it.</summary>
    internal static string FilterSymbol(int number) => string.Create(CultureInfo.InvariantCulture, $"generated:{FilterFunctionAppender.NamePrefix}{number}#1");

    private readonly IFilterFunctionSetAppender _filters = filters ?? throw new ArgumentNullException(nameof(filters));
    private readonly IFilterDispatcherEmitter _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));

    public AddedFilterCode Emit(AddedFilters added, IReadOnlyCollection<ManagedBodyEmission> bodies, InstructionModuleTarget target, IFunctionIndexResolver functions)
    {
        ArgumentNullException.ThrowIfNull(added);
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(functions);
        var emitted = new List<WasmFunctionDefinition>(added.Filters.Length);
        var indices = new Dictionary<int, int>(added.Filters.Length);
        _filters.Append(emitted, added.FirstFunction, indices, added.Filters,
            bodies.ToDictionary(static body => body.EnvironmentKey, static body => body.Environment, StringComparer.Ordinal), target, functions, [.. bodies.Select(static body => body.Record)]);
        return new([.. emitted], new(RuntimeAbi.ManagedFilterDispatcher,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedAddress),
            _dispatcher.Emit(added.Filters, indices, added.Earlier)));
    }
}
