// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IProgramEmitterFactory
{
    // The module emitter of a program with these layouts.
    IManagedModuleEmitter Create(ProgramMetadataServices metadata, ManagedLayoutSnapshot layouts);
}
