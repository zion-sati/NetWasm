// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface ICompilerSymbolSidecarSelector
{
    // The type and method symbols sidecars the request has a path for, failing if the compile did not produce one of them.
    CompilerSymbolSidecars Select(CompilerArtifactWriteRequest request);
}
