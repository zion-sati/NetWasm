// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// C# keeps the delegate of a lambda that may be asked for again, as one in the header or the body of a loop, in the closure
// it captures: `c; ldfld <>9__N; dup; brtrue next; pop; c; c; ldftn; newobj; dup; stloc t; stfld <>9__N; ldloc t`. Whatever
// reads the field makes the delegate where it finds null, so one that is made for the field alone, `c; c; ldftn; newobj;
// stfld <>9__N`, is left out. Otherwise the closure and the delegate keep each other after the last call of it is gone.
internal sealed class ClosureDelegateStoreRewriter(
    ICalledMethodResolver calledMethods,
    IDelegateMethodClassifier delegateMethods,
    IFieldRepository fields,
    INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        CilInstruction[]? kept = null;
        IReadOnlySet<int>? entered = null;
        for (var store = 0; store < body.Instructions.Length; store++)
        {
            if (!IsCacheStore(body.Instructions[store]) || Start(new(body.Instructions), store) is not { } start) continue;
            entered ??= _entries.Find(body);
            if (Enumerable.Range(start + 1, store - start).Any(index => entered.Contains(body.Instructions[index].Offset))) continue;
            kept ??= [.. body.Instructions];
            for (var index = start; index <= store; index++)
            {
                kept[index] = kept[index] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            }
        }

        return kept is null ? body : body with { Instructions = [.. kept] };
    }

    private bool IsCacheStore(CilInstruction instruction) =>
        instruction.Operation == CilOperation.StoreField &&
        _fields.GetField(CilOperands.FieldKey(instruction.Operand)).Name.StartsWith(ClosureLoad.DelegatePrefix, StringComparison.Ordinal);

    // Where the code of a new delegate and of the closure it is stored in starts.
    private int? Start(InstructionSequence sequence, int store)
    {
        var creation = sequence.Previous(store);
        if (creation < 0 || sequence.Instructions[creation].Operation != CilOperation.NewObject ||
            _calledMethods.Resolve(sequence.Instructions[creation]) is not { } constructor ||
            _delegateMethods.Classify(constructor) != DelegateMethodKind.Constructor) return null;
        var function = sequence.Previous(creation);
        return function >= 0 && sequence.Instructions[function].Operation == CilOperation.LoadFunction &&
            ClosureLoad.Before(sequence, function) is { } target
                ? ClosureLoad.Before(sequence, target.Start)?.Start
                : null;
    }
}
