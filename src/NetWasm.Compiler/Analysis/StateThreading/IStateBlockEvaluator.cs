// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateBlockEvaluator
{
    // What the point's block does when entered there, or null when the state cannot be followed through it.
    StateStep? Evaluate(StateThreadedMethod method, StatePoint point);
}
