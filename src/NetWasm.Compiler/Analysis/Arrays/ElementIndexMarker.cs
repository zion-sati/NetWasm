// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IElementIndexMarker
{
    // What follows an element access's index in a versioned loop's copy, so the bounds proof proves the access.
    ImmutableArray<CilInstruction> Mark(CilInstruction arrayLoad, CliTypeIdentity element);
}

// The array loaded again and InBoundsIndex.Of called on the index and it (InBoundsIndexAccessPlanner): the call returns
// the index and compiles to nothing.
internal sealed class ElementIndexMarker(IVectorLoopMethodResolver methods) : IElementIndexMarker
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ImmutableArray<CilInstruction> Mark(CilInstruction arrayLoad, CliTypeIdentity element)
    {
        ArgumentNullException.ThrowIfNull(arrayLoad);
        ArgumentNullException.ThrowIfNull(element);
        if (arrayLoad.Operation is not (CilOperation.LoadLocal or CilOperation.LoadArgument))
        {
            throw new ArgumentException("A marked index's array is loaded from a local or an argument.", nameof(arrayLoad));
        }
        return
        [
            new CilInstruction(0, 1, arrayLoad.Operation, arrayLoad.Operand) { SequencePointOffset = arrayLoad.LineOffset },
            new CilInstruction(0, 1, CilOperation.Call,
                new CilOperand.MethodInstance(_methods.Resolve(VectorLoopMethod.InBoundsIndex, element)))
            {
                SequencePointOffset = arrayLoad.LineOffset,
            },
        ];
    }
}
