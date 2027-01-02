// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.Stages;

// The link step, a build step of its own, merges the runtime and the native libraries into the module and optimizes it.
internal sealed class LinkedLaterModuleFinisher : IEmittedModuleFinisher
{
    public byte[] Finish(CompilationRun run, WasmModuleEmissionResult emitted, byte[] module) => module;
}
