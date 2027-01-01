// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel;

/// <summary>
/// A barebones program names its imports itself, as the canonical ABI does: a function of a WIT interface from the
/// interface's full name, and the ABI's own functions from <c>$root</c>. An import from anywhere else, such as <c>env</c> or
/// WASI Preview 1, cannot be part of a component. wasm-tools checks the names and signatures within an interface.
/// </summary>
public sealed class BarebonesComponentImportValidator(IWasmModuleImportReader imports) : IComponentImportModuleValidator
{
    private const string Root = "$root";
    private const string ExportPrefix = "[export]";
    private const string PreviewOne = "wasi_snapshot_preview1";

    private readonly IWasmModuleImportReader _imports = imports ?? throw new ArgumentNullException(nameof(imports));

    public void Validate(ComponentBuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var import = _imports.Read(request.CoreModulePath).FirstOrDefault(static candidate => !IsCanonical(candidate.Module));
        if (import is null) return;
        var reason = import.Module == PreviewOne
            ? "WASI Preview 1, which only a plain module can use"
            : "which is no WIT interface";
        throw ComponentException.Invalid(
            $"'{import.Name}' is imported from '{import.Module}', {reason}. A component imports from an interface by its full " +
            "name with its version, as in wasi:cli/stdout@0.3.2, and the canonical ABI's own functions from $root. Use those, " +
            "or set OutputType to CoreModule for a plain module.");
    }

    private static bool IsCanonical(string module)
    {
        var name = module.StartsWith(ExportPrefix, StringComparison.Ordinal) ? module[ExportPrefix.Length..] : module;
        var package = name.IndexOf(':', StringComparison.Ordinal);
        return name == Root || (package > 0 && name.IndexOf('/', package) > package + 1);
    }
}
