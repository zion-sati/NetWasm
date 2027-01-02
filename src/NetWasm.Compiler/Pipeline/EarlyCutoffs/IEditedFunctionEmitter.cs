// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedFunctionEmitter
{
    // The edited methods' functions, emitted against the last compile, or why one has no place in its module.
    CutoffFinding<EditedMethodPatch> Emit(WrittenMethods written, WasmMethodLoweringResult lowering,
        IReadOnlyDictionary<string, MethodRootMap> rootMaps, UnitReplay replay, KeptCompilation kept,
        ProgramMetadataServices metadata, WasmTarget target);
}
