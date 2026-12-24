// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface ICompilerRuntimeFeatureLister
{
    // The runtime features the compilation uses, ordered by name.
    string[] List(ManagedModuleCompilation compilation);
}
