// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedRootMapPlanner
{
    // Each edited method's root map by name, from the last compile's facts and the methods' own sites; each also joins
    // the edited methods' answers.
    IReadOnlyDictionary<string, MethodRootMap> Plan(EditedMethods analyzed, WasmMethodLoweringResult lowering,
        IValueLayoutProvider values, UnitAnswers answers, EditedAnswers edited, ProgramMetadataServices metadata);
}
