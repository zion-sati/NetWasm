// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFreshObjectTransfer
{
    // What is known after the instruction runs.
    FreshObjectState Step(FreshObjectMethod method, FreshObjectState state, CilInstruction instruction);
}
