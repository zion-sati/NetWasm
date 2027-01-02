// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class ProjectFilesGuard(IEndingCondition gone) : IProjectFilesGuard
{
    private readonly IEndingCondition _gone = gone ?? throw new ArgumentNullException(nameof(gone));

    public void Check()
    {
        if (_gone.Holds()) throw new LoadedCompilerReplacedException();
    }
}
