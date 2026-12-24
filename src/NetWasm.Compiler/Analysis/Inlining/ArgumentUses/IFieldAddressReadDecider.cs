// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ArgumentUses;

internal interface IFieldAddressReadDecider
{
    // Whether the address the instruction takes only reads a field of the slot.
    bool ReadsFieldOnly(CilMethodBody body, int address);
}
