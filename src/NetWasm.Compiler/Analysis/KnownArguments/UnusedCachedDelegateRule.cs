// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A delegate C# caches and that is only popped, as once its lambda runs in line, is neither made nor cached; the load of the
// field stays, since it can start a static constructor. The field then stays null, which only the code that would make the
// delegate can find (ICachedDelegateReadClassifier); its name is one C# reserves for itself. Making the delegate throws when
// the target of an instance method is null, so the target has to be the object the field's own type keeps for its lambdas,
// or null under a static method.
internal sealed class UnusedCachedDelegateRule(
    ICachedDelegateWindowFinder windows,
    ICachedDelegateFieldClassifier cachedFields,
    ICachedDelegateReadClassifier cachedReads,
    IStaticObjectReader staticObjects,
    IFieldRepository fields,
    ICalledMethodResolver calledMethods,
    INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly ICachedDelegateWindowFinder _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly ICachedDelegateFieldClassifier _cachedFields = cachedFields ?? throw new ArgumentNullException(nameof(cachedFields));
    private readonly ICachedDelegateReadClassifier _cachedReads = cachedReads ?? throw new ArgumentNullException(nameof(cachedReads));
    private readonly IStaticObjectReader _staticObjects = staticObjects ?? throw new ArgumentNullException(nameof(staticObjects));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        CilInstruction[]? rewritten = null;
        IReadOnlySet<int>? entered = null;
        for (var start = 0; start < body.Instructions.Length; start++)
        {
            if (body.Instructions[start].Operation == CilOperation.LoadStaticField &&
                _windows.Find(body, start, entered ??= _entries.Find(body)) is { } window && IsUnused(body, window))
            {
                rewritten ??= [.. body.Instructions];
                foreach (var position in (int[])
                    [window.Copy, window.Test, window.Drop, window.Target, window.Function, window.Creation, window.Keep, window.Store])
                {
                    rewritten[position] = rewritten[position] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
                }
            }
        }
        return rewritten is null ? body : body with { Instructions = [.. rewritten] };
    }

    private bool IsUnused(CilMethodBody body, CachedDelegateWindow window)
    {
        var instructions = body.Instructions;
        var next = new InstructionSequence(instructions).Next(window.Store);
        var field = instructions[window.Load].Operand;
        return next < instructions.Length && instructions[next].Operation == CilOperation.Pop &&
            _fields.GetField(CilOperands.FieldKey(field)).Name.StartsWith('<') &&
            _calledMethods.Resolve(instructions[window.Creation]) is { } constructor &&
            _calledMethods.Resolve(instructions[window.Function]) is { } method &&
            TargetIsNoMatter(instructions[window.Target], field, method) &&
            _cachedFields.HoldsOnly(field, constructor, method) &&
            _cachedReads.OnlyCaches(field);
    }

    private bool TargetIsNoMatter(CilInstruction target, CilOperand field, MethodInstanceModel method) => target.Operation switch
    {
        CilOperation.LoadNull => method.Definition.IsStatic,
        CilOperation.LoadStaticField => IsOfSameType(target.Operand, field) && _staticObjects.IsAlwaysSet(CilOperands.FieldKey(target.Operand)),
        _ => false,
    };

    // The load of the cache starts the static constructor that sets the target only when both belong to one instantiation.
    private bool IsOfSameType(CilOperand left, CilOperand right) => (left, right) switch
    {
        (CilOperand.FieldInstance one, CilOperand.FieldInstance other) => one.Value.DeclaringType.Equals(other.Value.DeclaringType),
        (CilOperand.Entity one, CilOperand.Entity other) => _fields.GetField(one.Key).DeclaringType == _fields.GetField(other.Key).DeclaringType,
        _ => false,
    };
}
