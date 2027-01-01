// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Interop;

// NetWasm's own modules and WASI's are the runtime's to supply, never the application's host's.
internal sealed class ApplicationImportModuleValidator(IHostImportModuleValidator names) : IHostImportModuleValidator
{
    private readonly IHostImportModuleValidator _names = names ?? throw new ArgumentNullException(nameof(names));

    public void Validate(ImmutableArray<string> modules)
    {
        _names.Validate(modules);
        if (modules.Any(ReservedImportModuleValidator.IsReserved)) throw NamedImportModuleValidator.Rejected();
    }
}
