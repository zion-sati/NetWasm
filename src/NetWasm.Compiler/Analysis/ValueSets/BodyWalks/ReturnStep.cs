// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A return, which ends a call of the method. A runtime-async method returns its task, which its body does not make.
internal sealed class ReturnStep(ITypedValueFlow values) : IValueFlowStep
{
    private readonly ITypedValueFlow _values = values ?? throw new ArgumentNullException(nameof(values));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.Return];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var method = walk.Body.Method;
        walk.Facts.Edges.Add(new(ValueSource.Constant(ValueSet.Of(1)), ValueNodeKey.End(method)));
        if (walk.Height == 0) return true;
        if (method.Definition.IsRuntimeAsync) walk.Take();
        else _values.Flow(walk, walk.Pop(), ValueNodeKey.Return(method), method.Signature.ReturnSignatureType);
        return true;
    }
}
