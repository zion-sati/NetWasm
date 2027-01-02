// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Holds the assemblies that a compile asked for once the next one starts from it, and lets go of all others.</summary>
internal sealed class HoldingAssemblyCommitter(ICompilationInputCommitter files, HeldCompileSlot slot, HeldAssemblies assemblies) : ICompilationInputCommitter
{
    private readonly ICompilationInputCommitter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly HeldCompileSlot _slot = slot ?? throw new ArgumentNullException(nameof(slot));
    private readonly HeldAssemblies _assemblies = assemblies ?? throw new ArgumentNullException(nameof(assemblies));

    public void Commit(LastCompilationInputs inputs, string report)
    {
        _files.Commit(inputs, report);
        _slot.Assemblies = _assemblies;
    }
}
