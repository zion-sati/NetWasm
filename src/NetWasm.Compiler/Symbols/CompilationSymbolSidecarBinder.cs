// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Symbols;

public interface ICompilationSymbolSidecarBinder
{
    CompilationResult Bind(
        CompilationResult result,
        RuntimeTypeSymbolTable types,
        string buildId,
        ImmutableArray<WasmStackTraceSymbol> methodSymbols,
        bool typeNames,
        bool stackTraces);
}

// A compile's symbols sidecars: type-symbols always, naming the exception types a host's crash report names,
// and the types whose names the program can read when it reads type names (NetWasmTypeNames and a name reader reached);
// method-symbols with NetWasmManagedStackTrace.
public sealed class CompilationSymbolSidecarBinder(ISymbolSidecarWriter writer) : ICompilationSymbolSidecarBinder
{
    private readonly ISymbolSidecarWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CompilationResult Bind(
        CompilationResult result,
        RuntimeTypeSymbolTable types,
        string buildId,
        ImmutableArray<WasmStackTraceSymbol> methodSymbols,
        bool typeNames,
        bool stackTraces)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(types);
        var named = types.Symbols.Where(symbol => types.ExceptionTypeIds.Contains(symbol.TypeId) ||
            typeNames && !types.UnnamedTypeIds.Contains(symbol.TypeId));
        return result with
        {
            TypeSymbols = _writer.Write(SymbolSidecarKind.Type, buildId, [.. named.Select(symbol =>
                new SymbolSidecarEntry(symbol.TypeId,
                    [symbol.Name, symbol.Namespace, symbol.FullName, symbol.DisplayName]))]),
            MethodSymbols = stackTraces
                ? _writer.Write(SymbolSidecarKind.Method, buildId, [.. (methodSymbols.IsDefault ? [] : methodSymbols)
                    .Select(symbol => new SymbolSidecarEntry(symbol.Id, [symbol.Name]))])
                : null,
        };
    }
}
