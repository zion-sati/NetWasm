// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateNumberWriter
{
    // Pushes a known number in the place of the instruction that computed it.
    void Write(StateWalk walk, CilInstruction source, int number, bool fromState);
}
