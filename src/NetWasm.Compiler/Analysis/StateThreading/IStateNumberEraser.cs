// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateNumberEraser
{
    // Takes back the push of a known number no instruction takes after all.
    void Erase(StateWalk walk, StateValue value);
}
