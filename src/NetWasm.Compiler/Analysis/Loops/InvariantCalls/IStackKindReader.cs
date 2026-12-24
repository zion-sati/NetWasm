// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface IStackKindReader
{
    // The kind an instruction leaves on top of the stack, for the operands of a division; Unknown when that takes
    // more than the instruction itself.
    CliValueKind Read(CallHoistingState state, int index);
}
