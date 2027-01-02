// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal sealed class WideLaneSumEmitter(IVectorLoopMethodResolver methods) : IWideLaneSumEmitter
{
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);

    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public WideLaneSum Emit(ElementwiseVectorCode code, int lanes)
    {
        ArgumentNullException.ThrowIfNull(code);
        var emitted = new EmittedCode(code);
        var broadcast = _methods.Resolve(VectorLoopMethod.Broadcast, Int64);
        var partial = new CilOperand.Index(code.NewLocal(broadcast.Signature.ReturnSignatureType));
        code.Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(0));
        code.Call(broadcast);
        code.Add(CilOperation.StoreLocal, partial);
        var begin = emitted.Take();

        var sum = _methods.Resolve(new VectorLoopOperator("op_Addition"), Int64);
        code.Add(CilOperation.LoadLocal, partial);
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(lanes));
        code.Call(_methods.Resolve(VectorLoopMethod.WidenInt32("WidenLower"), code.Lane));
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(lanes));
        code.Call(_methods.Resolve(VectorLoopMethod.WidenInt32("WidenUpper"), code.Lane));
        code.Call(sum);
        code.Call(sum);
        code.Add(CilOperation.StoreLocal, partial);
        var add = emitted.Take();

        code.Add(CilOperation.LoadLocal, partial);
        code.Call(_methods.Resolve(VectorLoopMethod.Sum, Int64));
        return new WideLaneSum(begin, add, emitted.Take());
    }
}
