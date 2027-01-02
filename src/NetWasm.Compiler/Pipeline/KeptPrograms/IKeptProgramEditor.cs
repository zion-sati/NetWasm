// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Puts edited methods, analyzed alone, in the place they had in the kept program.</summary>
internal interface IKeptProgramEditor
{
    CutoffFinding<ReachableProgram> Edit(ReachableProgram program, EditedMethodFacts edited, IReadOnlyDictionary<string, MethodContributionRecord> contributions);
}
