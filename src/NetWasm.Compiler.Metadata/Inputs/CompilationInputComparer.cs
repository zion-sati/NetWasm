// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Metadata.Inputs;

public sealed class CompilationInputComparer : ICompilationInputComparer
{
    private readonly IAssemblyInputComparer _assemblies;

    public CompilationInputComparer(IAssemblyInputComparer assemblies)
    {
        _assemblies = assemblies ?? throw new ArgumentNullException(nameof(assemblies));
    }

    public CompilationInputChanges Compare(CompilationInputs previous, CompilationInputs current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        return new([.. current.Assemblies.Select(assembly => _assemblies.Compare(previous.Find(assembly.Name), assembly))],
            previous.Assemblies.Count(assembly => current.Find(assembly.Name) is null));
    }
}
