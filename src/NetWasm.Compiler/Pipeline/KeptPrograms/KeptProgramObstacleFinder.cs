// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramObstacleFinder : IKeptProgramObstacleFinder
{
    public string? Find(CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.HotReloadAssemblies.Length != 0) return "a hot-reload build numbers what an edit adds";
        // Whether a constructor's this is young depends on every call of it.
        if (options.Collector?.HasGenerations == true) return "a collector with generations asks how the program reaches each constructor";
        // These read more of the program than is kept of it.
        if (options.DiagnosticTracePath is not null) return "the diagnostic files describe every method";
        if (options.CodeSplitting) return "code splitting divides the whole program";
        return options.VerifyImportParity ? "import parity compares whole programs" : null;
    }
}
