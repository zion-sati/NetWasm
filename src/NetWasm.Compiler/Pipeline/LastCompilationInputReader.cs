// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

internal sealed class LastCompilationInputReader(IUnitInputsLoader loader) : ILastCompilationInputReader
{
    private readonly IUnitInputsLoader _loader = loader ?? throw new ArgumentNullException(nameof(loader));

    public LastCompilationInputs? Read(CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        // A split compile is cut after emission, which the compiled units and the early cutoff do not
        // record, so it is always compiled whole.
        if (options.CodeSplitting || CompiledUnitPolicy.DirectoryFor(options) is not { } directory) return null;
        return _loader.Load(directory) is { } kept
            ? new(directory, CompilationInputsFormat.Read(kept.Bytes)) { Compile = kept.Compile }
            : new(directory, CompilationInputs.Empty);
    }
}
