// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Delegates;

// A delegate that is only popped leaves its target to be popped instead: nothing calls it once its method is called
// directly. A delegate over an instance method throws when its target is null, so that one goes only where the target is
// proven not null (INonNullBodyFlow); a static method may close over null.
internal sealed class UnusedDelegateRule(
    ICalledMethodResolver calledMethods,
    IDelegateMethodClassifier delegateMethods,
    INonFallthroughEntryFinder entries,
    INonNullBodyFlow nonNull) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly INonNullBodyFlow _nonNull = nonNull ?? throw new ArgumentNullException(nameof(nonNull));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method) return body;
        var instructions = body.Instructions;
        HashSet<int>? proven = null;
        var dropped = Unused(body).Where(made => ClosesOverStatic(instructions[made.Function]) ||
            (proven ??= [.. _nonNull.Solve(body, method).ProvenReceivers]).Contains(instructions[made.Creation].Offset)).ToArray();
        if (dropped.Length == 0) return body;
        var rewritten = instructions.ToBuilder();
        foreach (var (function, creation) in dropped)
        {
            rewritten[function] = Nop(rewritten[function]);
            rewritten[creation] = Nop(rewritten[creation]);
        }
        return body with { Instructions = rewritten.ToImmutable() };
    }

    private bool ClosesOverStatic(CilInstruction function) =>
        _calledMethods.Resolve(function) is { } method && method.Definition.IsStatic;

    // Each `ldftn; newobj; pop` that makes a delegate and that nothing enters part way.
    private List<(int Function, int Creation)> Unused(CilMethodBody body)
    {
        var unused = new List<(int, int)>();
        var instructions = body.Instructions;
        var sequence = new InstructionSequence(instructions);
        IReadOnlySet<int>? entered = null;
        for (var function = 0; function < instructions.Length; function++)
        {
            if (instructions[function].Operation != CilOperation.LoadFunction) continue;
            var creation = sequence.Next(function);
            var pop = sequence.Next(Math.Min(creation, instructions.Length - 1));
            if (pop < instructions.Length && instructions[pop].Operation == CilOperation.Pop &&
                instructions[creation].Operation == CilOperation.NewObject &&
                _calledMethods.Resolve(instructions[creation]) is { } constructor &&
                _delegateMethods.Classify(constructor) == DelegateMethodKind.Constructor &&
                !Enumerable.Range(function + 1, pop - function).Any(index => (entered ??= _entries.Find(body)).Contains(instructions[index].Offset)))
            {
                unused.Add((function, creation));
            }
        }
        return unused;
    }

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
