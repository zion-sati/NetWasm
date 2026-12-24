// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.NonNullBlocks;

internal interface INonNullSlotFinder
{
    // Which locals the flow leaves alone and which arguments are not null everywhere in the body.
    NonNullSlots Find(CilMethodBody body);
}
