// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Interop;

internal sealed class NamedImportModuleValidator : IHostImportModuleValidator
{
    public void Validate(ImmutableArray<string> modules)
    {
        if (modules.IsDefault || modules.Any(static module => string.IsNullOrWhiteSpace(module) || module.Contains('\0'))) throw Rejected();
    }

    internal static CompilerException Rejected() => new(new(DiagnosticCode.NativeInterop,
        "An import module must be named and cannot be a NetWasm or WASI import module."));
}
