// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A store to a local or argument, which keeps what its type does of the value.
internal sealed class VariableStoreStep(IKeptValueReader kept) : IValueFlowStep
{
    private readonly IKeptValueReader _kept = kept ?? throw new ArgumentNullException(nameof(kept));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.StoreLocal, CilOperation.StoreArgument];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var variable = TrackedVariable.Of(instruction);
        var stored = walk.Pop();
        walk.Escape(walk.Block, stored);
        if (walk.Variables.TypeOf(variable) is { } type)
            walk.Variables.Store(walk.Block, walk.Parts.CurrentIndex, variable, _kept.Read(walk, stored, type));
        return true;
    }
}
