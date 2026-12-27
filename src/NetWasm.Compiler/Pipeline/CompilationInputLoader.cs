// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationInputLoader(IUnitInputsLoader files) : ICompilationInputLoader
{
    private readonly IUnitInputsLoader _files = files ?? throw new ArgumentNullException(nameof(files));

    public LastCompilationInputs? Load(string directory) =>
        _files.Load(directory) is { } kept ? new(directory, CompilationInputsFormat.Read(kept.Bytes)) { Compile = kept.Compile } : null;
}
