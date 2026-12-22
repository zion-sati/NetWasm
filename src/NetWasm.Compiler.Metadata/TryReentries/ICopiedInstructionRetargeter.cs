// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface ICopiedInstructionRetargeter
{
    // An instruction the lowering keeps, its branch target, if any, in the lowered body.
    LoweredInstruction Retarget(CilInstruction instruction, TryEntryPlan plan, TryEntryPlacement placement);
}
