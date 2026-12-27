// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Cli;

// Where the command line says.
internal sealed class CompileFilePlacer : ICompileFilePlacer
{
    public CompileFiles Place(CompileCliOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new(options.Input, options.Output, options.CallbackObject ?? Path.ChangeExtension(options.Output, ".callbacks.o"))
        {
            RuntimeLayout = options.RuntimeLayout,
            InteropManifest = options.InteropManifest,
            CompilerMetadata = options.CompilerMetadata,
            TypeSymbols = options.TypeSymbols,
            MethodSymbols = options.MethodSymbols,
        };
    }
}
