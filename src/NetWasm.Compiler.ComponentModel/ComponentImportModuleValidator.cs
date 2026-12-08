// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel;

public interface IComponentImportModuleValidator
{
    void Validate(ComponentBuildRequest request);
}

/// <summary>
/// A component imports host functions through WIT, so nothing it links may import from an import module: a
/// <c>[WasmImportLinkage]</c> library or a declared import or JavaScript module, the program's or a reference's. A
/// declared module the application and runtime modules do not import from is neither bundled nor required, as in raw
/// output, so a component may reference a library built for the browser and leave its JavaScript uncalled.
/// </summary>
public sealed class ComponentImportModuleValidator(IWasmModuleImportReader imports) : IComponentImportModuleValidator
{
    private readonly IWasmModuleImportReader _imports = imports ?? throw new ArgumentNullException(nameof(imports));

    public void Validate(ComponentBuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var modules = request.ManifestInputs.ImportModules;
        if (modules.IsDefaultOrEmpty)
        {
            return;
        }
        var declared = modules.ToHashSet(StringComparer.Ordinal);
        foreach (var path in (string?[])[request.CoreModulePath, request.RuntimeModulePath])
        {
            if (string.IsNullOrEmpty(path))
            {
                continue;
            }
            var import = _imports.Read(path).FirstOrDefault(candidate => declared.Contains(candidate.Module));
            if (import is not null)
            {
                throw ComponentException.Invalid(
                    $"'{import.Name}' is imported from '{import.Module}', which needs raw WebAssembly output: use " +
                    "JsModule, or set NetWasmRawWasm=true for an executable. A component imports host functions " +
                    "through WIT.");
            }
        }
    }
}
