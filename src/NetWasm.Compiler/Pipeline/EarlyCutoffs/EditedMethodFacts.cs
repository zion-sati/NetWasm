// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// Edited methods that add to the program what they added before: their analyses, the calls receiver flow dispatches and
/// their by-ref effects.
/// </summary>
internal sealed record EditedMethodFacts(EditedMethods Analyzed, EditedFlowCalls FlowCalls, EditedByRefEffects ByRefEffects);
