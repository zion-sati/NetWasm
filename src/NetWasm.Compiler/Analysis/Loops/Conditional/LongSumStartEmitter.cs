// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal sealed class LongSumStartEmitter : ILongSumStartEmitter
{
    public void Emit(ElementwiseVectorCode code, int local)
    {
        ArgumentNullException.ThrowIfNull(code);
        // From -2^62 up to but not including 2^62.
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(local));
        code.Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(1L << 62));
        code.Add(CilOperation.Add);
        code.Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(long.MaxValue));
        code.Add(CilOperation.BranchIfGreaterThanUnsigned, LaneFoldCode.Restart);
    }
}
