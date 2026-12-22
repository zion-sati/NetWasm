// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedFlowCallPairer
{
    // The calls receiver flow dispatches, paired with the last compile's, or why the calls do not pair.
    CutoffFinding<EditedFlowCalls> Pair(EditedMethods analyzed, IReadOnlyDictionary<string, MethodContributionRecord> previous,
        CompilationPreparation preparation);
}
