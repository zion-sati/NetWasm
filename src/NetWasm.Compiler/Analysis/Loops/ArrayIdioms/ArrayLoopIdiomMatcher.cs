// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class ArrayLoopIdiomMatcher : IArrayLoopIdiomMatcher
{
    private readonly ILoopBoundReader _bounds;
    private readonly IIntCounterStepReader _steps;
    private readonly IFillIdiomMatcher _fills;
    private readonly ICopyIdiomMatcher _copies;

    public ArrayLoopIdiomMatcher(
        ILoopBoundReader bounds,
        IIntCounterStepReader steps,
        IFillIdiomMatcher fills,
        ICopyIdiomMatcher copies)
    {
        _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));
        _steps = steps ?? throw new ArgumentNullException(nameof(steps));
        _fills = fills ?? throw new ArgumentNullException(nameof(fills));
        _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    }

    public IdiomCall? Match(CilMethodBody method, int jump, int condition, LoopFacts facts)
    {
        ArgumentNullException.ThrowIfNull(method);
        var instructions = method.Instructions;
        if (instructions[condition] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } } ||
            _bounds.Read(instructions, condition + 1, counter) is not { } test ||
            instructions[test.Branch].Operand is not CilOperand.BranchTarget { Offset: var start } ||
            start != instructions[jump + 1].Offset ||
            condition - 4 <= jump || _steps.Read(instructions.AsSpan()[(condition - 4)..], method.LocalSignatureTypes) != counter)
        {
            return null;
        }
        var store = condition - 5;
        if (instructions[store] is not { Operation: CilOperation.StoreArrayElement, Operand: CilOperand.TypeIdentity { Value: var element } } ||
            !ArrayLoopInstructions.IsPrimitive(element))
        {
            return null;
        }
        var site = new IdiomSite(instructions, jump, store, counter, element, test, facts);
        return _fills.Match(site) ?? _copies.Match(site);
    }
}
