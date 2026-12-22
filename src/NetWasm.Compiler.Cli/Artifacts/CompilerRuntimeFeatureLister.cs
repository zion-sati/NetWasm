// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Cli.Artifacts;

internal sealed class CompilerRuntimeFeatureLister : ICompilerRuntimeFeatureLister
{
    public string[] List(ManagedModuleCompilation compilation)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        return compilation.RuntimeFeatures.IsDefault
            ? []
            : [.. compilation.RuntimeFeatures.Order(StringComparer.Ordinal)];
    }
}
