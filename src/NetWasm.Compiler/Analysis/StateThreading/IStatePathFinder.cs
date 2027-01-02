// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStatePathFinder
{
    // The method split by its state, or null when the state cannot be followed everywhere, no branch depends on it, or
    // the split holds more instructions than the limit.
    StatePaths? Find(StateThreadedMethod method, int instructionLimit);
}
