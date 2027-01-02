// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;

// The CoreLib preflights a program runs before its own code, in order, each only when reachable: loading the
// symbols sidecars (rooted by NetWasmTypeNames or NetWasmManagedStackTrace), so that names and frames are ready
// for anything that follows, then local time. A process entry runs them; a module without one runs none and
// reads both at first use, and only reports whether it reaches local time. A synchronous WIT export's task may
// never wait, while reading a file waits on wasi:filesystem: a module with synchronous WIT exports skips the
// symbols files and reads type and method IDs. A JavaScript host's raw module still loads them, as its host
// completes the read or answers that it cannot.
internal sealed class StartupPreflightMethodSelector(
    IStartupPreflightClassifier preflights,
    IMethodRepository methods) : IStartupPreflightMethodSelector
{
    private readonly IStartupPreflightClassifier _preflights =
        preflights ?? throw new ArgumentNullException(nameof(preflights));
    private readonly IMethodRepository _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));

    public StartupPreflights Select(WasmEmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var loadsSymbols = request.LoadsSymbols;
        var found = new SortedDictionary<StartupPreflight, EntityKey>();
        foreach (var key in request.Methods.Keys)
        {
            if (_preflights.Classify(_methods.GetMethod(key)) is { } preflight && (preflight == StartupPreflight.LocalTime || loadsSymbols))
            {
                found[preflight] = key;
            }
        }
        if (!request.PreloadsTypeNames) found.Remove(StartupPreflight.TypeSymbols);
        return new([.. found.Values], found.ContainsKey(StartupPreflight.LocalTime));
    }
}
