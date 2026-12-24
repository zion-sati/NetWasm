// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface ICompilerRuntimeLayoutBuilder
{
    // The runtime layout sidecar: schema 3, or schema 4 naming the callback object file when the compilation has native callbacks.
    CompilerRuntimeLayout Build(ManagedModuleCompilation compilation, string callbackObjectPath);
}
