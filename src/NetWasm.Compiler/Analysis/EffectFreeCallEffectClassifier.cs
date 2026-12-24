// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A body's instruction effects with its direct calls to effect-free methods (CilMethodBody.EffectFreeCallees, which the
// EffectFreeCallProgramReducer records) taking none; every other instruction takes the effect the inner classifier
// gives it.
internal sealed class EffectFreeCallEffectClassifier(
    IInstructionEffectClassifier inner, IDirectCallReader directCalls, ImmutableHashSet<string> callees) : IInstructionEffectClassifier
{
    private readonly IInstructionEffectClassifier _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IDirectCallReader _directCalls = directCalls ?? throw new ArgumentNullException(nameof(directCalls));
    private readonly ImmutableHashSet<string> _callees = callees ?? throw new ArgumentNullException(nameof(callees));

    public InstructionEffect Classify(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, int index, int blockStart) =>
        _directCalls.Read(instructions[index]) is { } callee && _callees.Contains(callee.CanonicalName)
            ? InstructionEffect.None
            : _inner.Classify(instructions, entryStacks, index, blockStart);
}
