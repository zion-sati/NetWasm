// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface IEmittedModuleFinisher
{
    // The module the compile returns, from the one it emitted; `module` is that without the pieces cut from it.
    byte[] Finish(CompilationRun run, WasmModuleEmissionResult emitted, byte[] module);
}
