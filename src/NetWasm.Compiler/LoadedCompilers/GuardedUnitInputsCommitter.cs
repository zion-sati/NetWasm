// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class GuardedUnitInputsCommitter(IUnitInputsCommitter files, IProjectFilesGuard guard) : IUnitInputsCommitter
{
    private readonly IUnitInputsCommitter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IProjectFilesGuard _guard = guard ?? throw new ArgumentNullException(nameof(guard));

    public void Commit(string location, UnitKeptInputs inputs, string report)
    {
        _guard.Check();
        _files.Commit(location, inputs, report);
    }
}
