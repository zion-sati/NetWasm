// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// A page gets the modules JSHost.ImportAsync completes with when it opens the program, so it has none that an edit names first.
/// </summary>
internal sealed class ImportedModuleFinder(IJSHostModuleImportFinder modules) : IProgramObstacleFinder
{
    private readonly IJSHostModuleImportFinder _modules = modules ?? throw new ArgumentNullException(nameof(modules));

    public string? Find(RunningProgramEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        // Another URL may be another module of the same name.
        var had = edit.Running.ModuleImports.Select(static import => (import.Module, import.Url)).ToHashSet();
        var added = _modules.Find(edit.Program).Imports.Where(import => import.Module is not null && !had.Contains((import.Module, import.Url)))
            .Select(static import => import.Module).Min(StringComparer.Ordinal);
        return added is null ? null : $"the edit imports the module '{added}', which the running app does not have";
    }
}
