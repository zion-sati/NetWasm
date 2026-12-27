// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.NativeInterop;

// NetWasm's own modules and WASI's interfaces are the runtime's and the component model's to supply, never an application
// import's. A barebones program has neither, so its imports are checked without this.
public sealed class ReservedImportModuleValidator(INativeDeclarationValidator declarations) : INativeDeclarationValidator
{
    private readonly INativeDeclarationValidator _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));

    public void Validate(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition.NativeImport is { HasWasmImportLinkage: true, LibraryName: { } module } && IsReserved(module))
        {
            throw new CompilerException(new(DiagnosticCode.NativeInterop,
                "A [WasmImportLinkage] library name cannot be a NetWasm or WASI import module.", method.CanonicalName));
        }
        _declarations.Validate(method);
    }

    public static bool IsReserved(string module) =>
        module.StartsWith("netwasm.", StringComparison.Ordinal) ||
        module.StartsWith("netwasm:", StringComparison.Ordinal) ||
        module.StartsWith("wasi:", StringComparison.Ordinal) ||
        module.StartsWith("wasi_", StringComparison.Ordinal);
}
