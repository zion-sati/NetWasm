// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedAnswerPlanner
{
    // The answers the edited methods' facts and literals give, or why the last compile does not hold one they need.
    CutoffFinding<EditedAnswers> Plan(EditedMethodFacts facts, UnitProgramFacts program, ProgramMetadataServices metadata,
        EarlyCutoffStackTraces? stackTraces, EditedStaticData data, UnitAnswers last);
}
