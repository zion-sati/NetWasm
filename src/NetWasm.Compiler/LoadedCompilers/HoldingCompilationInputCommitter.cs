// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Holds the inputs that it keeps on the disk, so that they are not read back from there.</summary>
internal sealed class HoldingCompilationInputCommitter(ICompilationInputCommitter files, HeldInputs held) : ICompilationInputCommitter
{
    private readonly ICompilationInputCommitter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly HeldInputs _held = held ?? throw new ArgumentNullException(nameof(held));

    public void Commit(LastCompilationInputs inputs, string report)
    {
        // If they are not all on the disk, what was held before is not there any more either.
        _held.Last = null;
        _files.Commit(inputs, report);
        _held.Last = inputs;
    }
}
