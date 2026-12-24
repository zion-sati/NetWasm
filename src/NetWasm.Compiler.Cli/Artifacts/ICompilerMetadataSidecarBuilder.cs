// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface ICompilerMetadataSidecarBuilder
{
    // The compiler metadata sidecar: target, runtime features and the function imports the module needs.
    CompilerMetadataSidecar Build(ManagedModuleCompilation compilation);
}
