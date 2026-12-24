// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface ICompilerCallbackObjectWriter
{
    // Writes the native callback object file, or removes a stale one when the compilation has no native callbacks.
    void Write(string path, WasmNativeCallbackSupportArtifact? support);
}
