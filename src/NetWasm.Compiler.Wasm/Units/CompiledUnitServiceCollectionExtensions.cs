// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Units;

internal static class CompiledUnitServiceCollectionExtensions
{
    // Registers compiled units off; a compile that keeps units replaces the state with its own.
    public static IServiceCollection AddCompiledUnits(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(new CompiledUnitState(null));
        services.AddSingleton<IWasmIndexOperandScanner, WasmIndexOperandScanner>();
        services.AddSingleton<IWasmFunctionSymbolBuilder, WasmFunctionSymbolBuilder>();
        services.AddSingleton<ICompiledUnitSymbolBinder, CompiledUnitSymbolBinder>();
        services.AddSingleton<ICompiledUnitPreparer, CompiledUnitPreparer>();
        services.AddSingleton<IUnitExceptionGroupDescriber, UnitExceptionGroupDescriber>();
        services.AddSingleton<ICompiledUnitCapturer, CompiledUnitCapturer>();
        services.AddSingleton<IUnitAskedQueryReader, UnitAskedQueryReader>();
        services.AddSingleton<ICompiledUnitPublisher, CompiledUnitPublisher>();
        return services;
    }
}
