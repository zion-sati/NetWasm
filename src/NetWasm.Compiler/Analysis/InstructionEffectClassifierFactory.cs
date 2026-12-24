// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IInstructionEffectClassifierFactory
{
    // The effect classifier for the instructions of one validated body.
    IInstructionEffectClassifier For(ValidatedControlFlowGraph validated);
}

// The inner classifier, the effect-free call decorator over it for a body that calls an effect-free method, and over
// those, for a body with a field read, a field's address or an array's length, the reads that cannot throw with the
// body's null check proof, which is walked only then.
internal sealed class InstructionEffectClassifierFactory(
    IInstructionEffectClassifier inner, IDirectCallReader directCalls, IObjectNullCheckPlanner nonNull)
    : IInstructionEffectClassifierFactory
{
    private readonly IInstructionEffectClassifier _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IDirectCallReader _directCalls = directCalls ?? throw new ArgumentNullException(nameof(directCalls));
    private readonly IObjectNullCheckPlanner _nonNull = nonNull ?? throw new ArgumentNullException(nameof(nonNull));

    public IInstructionEffectClassifier For(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var body = validated.Graph.MethodBody;
        var effects = body.EffectFreeCallees.IsEmpty ? _inner : new EffectFreeCallEffectClassifier(_inner, _directCalls, body.EffectFreeCallees);
        return body.Instructions.Any(static instruction => instruction.Operation is
            CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.LoadArrayLength)
            ? new NonThrowingReadEffectClassifier(effects, _nonNull.Plan(validated))
            : effects;
    }
}
