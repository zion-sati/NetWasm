// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A new object, or a struct value its constructor fills.
internal sealed class NewObjectStep(ICalledMethodResolver calls, ICallArgumentPasser arguments) : IValueFlowStep
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ICallArgumentPasser _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.NewObject];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (_calls.Resolve(instruction) is not { } constructor) return false;
        _arguments.Pass(walk, constructor, null);
        walk.Facts.Calls.Add(new(ValueCallKind.Direct, "", constructor));
        if (!constructor.DeclaringType.IsValueType) walk.Facts.Constructed.Add(constructor.DeclaringType);
        walk.Push(constructor.DeclaringType.IsValueType ? ValueSource.Unfollowed : ValueSource.Object);
        return true;
    }
}
