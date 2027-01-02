// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A function whose address is taken can run from anywhere.
internal sealed class FunctionAddressStep(ICalledMethodResolver calls) : IValueFlowStep
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.LoadFunction];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (_calls.Resolve(instruction) is not { } function) return false;
        walk.Facts.Calls.Add(new(ValueCallKind.Escape, "", function));
        walk.Push(ValueSource.Unfollowed);
        return true;
    }
}
