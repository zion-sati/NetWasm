// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IEmittedUnitCommitter
{
    // Keeps the units the emission compiled, and the compile for a later one to patch.
    void Commit(CompiledUnitState? units, byte[] module, ManagedLayoutSnapshot layouts, ReachableProgram program, ProgramNumbers numbers,
        ProgramMetadataServices metadata);
}
