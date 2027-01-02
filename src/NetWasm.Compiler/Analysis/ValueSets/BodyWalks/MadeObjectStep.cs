// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// An instruction that gives an object whatever it takes, or throws: a new array, an object's type, or the reflection object of a
// token. A type made of a handle that names none may be null.
internal sealed class MadeObjectStep(IUnknownValueStep unknown) : IValueFlowStep
{
    private readonly IUnknownValueStep _unknown = unknown ?? throw new ArgumentNullException(nameof(unknown));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [
            CilOperation.NewArray, CilOperation.NewRectangularArray, CilOperation.NewBoundedRectangularArray,
            CilOperation.GetObjectType, CilOperation.MaterializeType, CilOperation.MaterializeMethod, CilOperation.MaterializeField,
        ];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (instruction.Operation == CilOperation.MaterializeType && !CilTypeMaterialization.IsConstant(instruction)) return false;
        _unknown.Apply(instruction, walk);
        walk.Pop();
        walk.Push(ValueSource.Object);
        return true;
    }
}
