// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

internal interface ILoopEntryConstantReader
{
    // The int constant a local or argument nothing takes the address of holds when the loop is entered, if the block
    // before the loop stores one; null otherwise.
    int? Read(LoopMethod method, NaturalLoop loop, Slot slot);
}
