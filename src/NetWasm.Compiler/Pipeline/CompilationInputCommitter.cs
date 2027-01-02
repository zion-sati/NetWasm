// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationInputCommitter(IUnitInputsCommitter files) : ICompilationInputCommitter
{
    private readonly IUnitInputsCommitter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Commit(LastCompilationInputs inputs, string report)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        _files.Commit(inputs.Directory, new(CompilationInputsFormat.Write(inputs.Inputs), inputs.Compile), report);
    }
}
