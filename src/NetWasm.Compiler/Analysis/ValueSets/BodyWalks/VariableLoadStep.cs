// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A load of a local or argument.
internal sealed class VariableLoadStep : IValueFlowStep
{
    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.LoadLocal, CilOperation.LoadArgument];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var variable = TrackedVariable.Of(instruction);
        if (walk.Variables.TypeOf(variable) is null) walk.Push(ValueSource.Unfollowed);
        else walk.Push(walk.Variables.Load(walk.Block, variable));
        return true;
    }
}
