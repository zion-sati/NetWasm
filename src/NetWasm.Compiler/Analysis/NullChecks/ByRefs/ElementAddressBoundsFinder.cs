// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// The bounds are found only for a body that also takes an array's data reference.
internal sealed class ElementAddressBoundsFinder(
    IIntrinsicCallReader intrinsicCalls, IArrayIndexBoundsAnalysis bounds) : IElementAddressBoundsFinder
{
    private readonly IIntrinsicCallReader _intrinsicCalls = intrinsicCalls ??
        throw new ArgumentNullException(nameof(intrinsicCalls));
    private readonly IArrayIndexBoundsAnalysis _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));

    public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Find(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var adds = new HashSet<int>();
        var data = false;
        foreach (var instruction in controlFlow.Graph.MethodBody.Instructions)
        {
            switch (_intrinsicCalls.Read(instruction)?.Intrinsic)
            {
                case RuntimeIntrinsic.UnsafeAdd:
                    adds.Add(instruction.Offset);
                    break;
                case RuntimeIntrinsic.GetArrayDataReference:
                    data = true;
                    break;
            }
        }
        return data && adds.Count != 0 ? _bounds.BoundsAt(controlFlow, adds) : new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>();
    }
}
