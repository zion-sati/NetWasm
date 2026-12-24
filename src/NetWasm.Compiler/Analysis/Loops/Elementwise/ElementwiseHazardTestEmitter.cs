// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal sealed class ElementwiseHazardTestEmitter(IVectorLoopMethodResolver methods) : IElementwiseHazardTestEmitter
{
    private const int VectorBytes = 16;

    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public void Emit(ElementwiseVectorCode code, IEnumerable<ElementwiseHazard> hazards, CilOperand.BranchTarget scalar)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(hazards);
        ArgumentNullException.ThrowIfNull(scalar);
        foreach (var hazard in hazards)
        {
            if (hazard is OverlapHazard overlap)
            {
                Overlap(code, overlap);
                code.Add(CilOperation.BranchIfTrue, scalar);
                continue;
            }
            var arrays = (SameArrayHazard)hazard;
            code.Emit([arrays.First, arrays.Second]);
            code.Add(CilOperation.BranchIfEqual, scalar);
        }
    }

    // Pushes 1 when the elements lie from 1 to 15 bytes apart either way, or none unless they may coincide. The distance
    // is the same in every iteration and, between elements of one object, whatever a collection moves; elements of two
    // objects never overlap.
    private void Overlap(ElementwiseVectorCode code, OverlapHazard overlap)
    {
        var distance = code.NewLocal(CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt));
        Address(code, overlap.Stored);
        Address(code, overlap.Accessed);
        code.Add(CilOperation.Subtract);
        if (overlap.Distance != 0)
        {
            Native(code, overlap.Distance * (VectorBytes / code.Lanes));
            code.Add(CilOperation.Add);
        }
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(distance));
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(distance));
        Native(code, VectorBytes - 1);
        code.Add(CilOperation.Add);
        Native(code, 2 * VectorBytes - 1);
        code.Add(CilOperation.CompareLessThanUnsigned);
        if (!overlap.MayCoincide) return;
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(distance));
        Native(code, 0);
        code.Add(CilOperation.CompareGreaterThanUnsigned);
        code.Add(CilOperation.BitwiseAnd);
    }

    private void Address(ElementwiseVectorCode code, ElementwiseBase elements)
    {
        code.Emit([elements.Load]);
        if (!elements.IsSpan) code.Call(_methods.Resolve(VectorLoopMethod.ArrayData, elements.Type));
        code.Add(CilOperation.ConvertNativeInt);
    }

    private static void Native(ElementwiseVectorCode code, int value)
    {
        code.Constant(value);
        code.Add(CilOperation.ConvertNativeInt);
    }
}
