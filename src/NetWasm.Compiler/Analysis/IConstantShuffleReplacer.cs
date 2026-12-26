// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IConstantShuffleReplacer
{
    // The instruction that does the call's shuffle by its constant indices, or null where the call has to stay.
    CilInstruction? Replace(CilInstruction call, ConstantShuffle shuffle);
}
