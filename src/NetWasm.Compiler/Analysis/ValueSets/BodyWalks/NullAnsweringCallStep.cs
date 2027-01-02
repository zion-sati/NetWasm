// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A call whose result tells of an argument: a branch on `string.IsNullOrEmpty(text)` leads to code where text is not null.
internal sealed class NullAnsweringCallStep(IValueFlowStep call, ICalledMethodResolver calls, INullAnswerReader answers) : IValueFlowStep
{
    private readonly IValueFlowStep _call = call ?? throw new ArgumentNullException(nameof(call));
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly INullAnswerReader _answers = answers ?? throw new ArgumentNullException(nameof(answers));

    public IReadOnlyList<CilOperation> Operations => _call.Operations;

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (_calls.Resolve(instruction) is not { } callee || _answers.Read(callee) is not { } answer) return _call.Apply(instruction, walk);
        var argument = walk.Below(callee.Signature.ParameterSignatureTypes.Length - 1 - answer.Argument);
        if (!_call.Apply(instruction, walk)) return false;
        walk.Push(walk.Pop() with { Answered = new(argument, answer.Value) });
        return true;
    }
}
