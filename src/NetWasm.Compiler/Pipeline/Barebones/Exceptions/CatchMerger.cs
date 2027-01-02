// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

// Makes the catches of one try one catch of object. Each clause's handler comes after its test: a type test, or its when condition.
// The one after the last throws the object on, which is no new throw.
internal sealed class CatchMerger : ICatchMerger
{
    private static readonly CliTypeIdentity ResultType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    public void Merge(CatchDraft draft, ImmutableArray<int> clauses, ThrownExceptionMethods methods)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(methods);
        if (clauses.IsDefaultOrEmpty) throw new ArgumentException("A try has a catch.", nameof(clauses));
        for (var index = 1; index < clauses.Length; index++)
        {
            if (Start(draft.Regions[clauses[index]]) != End(draft.Regions[clauses[index - 1]]))
                throw new CompilerException(new(DiagnosticCode.UnsupportedCil, "the catches of a try must follow each other", draft.Method.Name));
        }
        var caught = new CilBodyLocal(CaughtTypes.Object);
        var tests = clauses.Select(static _ => new CilBodyLabel()).Append(new()).ToArray();
        for (var index = 0; index < clauses.Length; index++)
        {
            var clause = draft.Regions[clauses[index]];
            CilBodyElement[] start = index == 0 ? [CilBodyElements.Store(caught), CilBodyElements.Mark(tests[0])] : [CilBodyElements.Mark(tests[index])];
            if (clause.Kind == CilExceptionRegionKind.Catch) draft.AddAfter(clause.HandlerOffset, [.. start, .. TypeTest(clause.CatchTypeIdentity!, caught, tests[index + 1])]);
            else draft.AddRegion(clauses[index], Condition(draft, clause, start, caught, tests[index + 1], methods));
        }
        var end = End(draft.Regions[clauses[^1]]);
        draft.AddBefore(end, [CilBodyElements.Mark(tests[^1]), CilBodyElements.Load(caught), CilBodyElements.Op(CilOperation.Throw)]);
        draft.ReplaceRegion(clauses[0], region => region with
        {
            Kind = CilExceptionRegionKind.Catch,
            CatchType = null,
            CatchTypeIdentity = CaughtTypes.Object,
            FilterStart = null,
            HandlerStart = draft.At(Start(draft.Regions[clauses[0]])),
            HandlerEnd = draft.At(end),
        });
        foreach (var clause in clauses.Skip(1)) draft.RemoveRegion(clause);
    }

    private static int Start(CilExceptionRegion clause) => clause.FilterOffset ?? clause.HandlerOffset;

    private static int End(CilExceptionRegion clause) => clause.HandlerOffset + clause.HandlerLength;

    private static IEnumerable<CilBodyElement> TypeTest(CliTypeIdentity type, CilBodyLocal caught, CilBodyLabel next)
    {
        if (CaughtTypes.TakesEvery(type)) return [CilBodyElements.Load(caught)];
        var matching = new CilBodyLocal(type);
        return
        [
            CilBodyElements.Load(caught), CilBodyElements.Op(CilOperation.IsInstance, new CilOperand.TypeIdentity(type)), CilBodyElements.Store(matching),
            CilBodyElements.Load(matching), CilBodyElements.Branch(CilOperation.BranchIfFalse, next),
            CilBodyElements.Load(matching),
        ];
    }

    // The code of a when condition, whose own exceptions are caught by the region this returns, and what follows it.
    private static CilBodyRegion Condition(CatchDraft draft, CilExceptionRegion clause, CilBodyElement[] first, CilBodyLocal caught, CilBodyLabel next,
        ThrownExceptionMethods methods)
    {
        var result = new CilBodyLocal(ResultType);
        var (start, handler, end) = (new CilBodyLabel(), new CilBodyLabel(), new CilBodyLabel());
        draft.Rewrite(Start(clause), clause.HandlerOffset, element => element is CilBodyElement.Instruction { Operation: CilOperation.EndFilter }
            ? [CilBodyElements.Store(result), CilBodyElements.Branch(CilOperation.Leave, end)]
            : null);
        // The test before this one branches here, and a branch does not enter a protected block.
        draft.AddAfter(Start(clause), [.. first, CilBodyElements.Op(CilOperation.Nop), CilBodyElements.Mark(start), CilBodyElements.Load(caught)]);
        draft.AddBefore(clause.HandlerOffset,
        [
            CilBodyElements.Mark(handler), CilBodyElements.Call(methods.Release),
            CilBodyElements.Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), CilBodyElements.Store(result), CilBodyElements.Branch(CilOperation.Leave, end),
            CilBodyElements.Mark(end), CilBodyElements.Load(result), CilBodyElements.Branch(CilOperation.BranchIfFalse, next),
            CilBodyElements.Load(caught),
        ]);
        return new(CilExceptionRegionKind.Catch, start, handler, handler, end) { CatchTypeIdentity = CaughtTypes.Object };
    }
}
