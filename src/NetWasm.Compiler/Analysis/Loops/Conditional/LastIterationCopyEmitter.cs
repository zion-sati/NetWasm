// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal sealed class LastIterationCopyEmitter(IVectorLoopMethodResolver methods) : ILastIterationCopyEmitter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public void Emit(ElementwiseVectorCode code, GuardedBody body)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(body);
        foreach (var (local, copy) in body.Copies)
        {
            code.Emit([copy.Array]);
            code.Counter(copy.Offset - 1);
            if (copy.Span is { } indexer)
            {
                if (indexer.Conversion is { } conversion) code.Emit([conversion]);
                code.Emit([indexer.Add]);
                code.Call(_methods.Resolve(VectorLoopMethod.NonZeroAddress, copy.Type));
                code.Add(CilOperation.LoadObject, new CilOperand.TypeIdentity(copy.Type));
            }
            else
            {
                code.Add(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(copy.Type));
            }
            code.Add(CilOperation.StoreLocal, new CilOperand.Index(local));
        }
        foreach (var (local, alias) in body.Aliases)
        {
            code.Counter(-1);
            code.Constant(alias.Scale);
            code.Add(CilOperation.Multiply);
            code.Constant(alias.Offset);
            code.Add(CilOperation.Add);
            code.Add(CilOperation.StoreLocal, new CilOperand.Index(local));
        }
    }
}
