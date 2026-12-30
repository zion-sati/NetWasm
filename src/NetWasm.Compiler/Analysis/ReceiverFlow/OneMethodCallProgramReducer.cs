// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A virtual or interface call whose receivers the receiver flow found all run one method
// (DispatchCallSiteModel.RunsOneMethod) names that method where only its own type's objects run it: it is final, or its
// type is sealed. The call keeps callvirt, so its receiver is still checked for null, and emission calls the method
// directly as it did; the managed inliner now sees the method, which the declaration hid from it. A method that is
// neither keeps the declaration, which emission calls directly all the same. Only a class's method with a managed body
// is named: an interface's default method, a value type's (called on the box), a static helper (an array's interface
// methods), an intrinsic or an import keeps the call emission makes of it.
//
// A sealed type's override is named in place: the call keeps its offset and still waits for the flow, so the rename is
// recorded (RenamedCalls) and the flow's later builds match it to the first build's call and keep its admission. The
// inliner takes a callvirt only of a final method, so only that rename lets it inline. A body that names a final method
// asks to be optimized again, and inlining renumbers the whole body, where the flow's later builds find only the
// admissions of the method's own calls, by their keys (ClosureReceiverFlow.ByCallSite): a final method is named only
// where no call an inlined body brought has targets that depend on its receivers, unless that call is named for a final
// method too, so no admission is lost; and only a final method that has had no such call of its own in any round, which
// inlining would move into the caller (the inliner inlines the method's IL, not the body a reduction left it).
internal sealed class OneMethodCallProgramReducer(
    IDelegateTypeRecognizer delegates,
    ICompilerHandledCallClassifier handledCalls,
    ITypeDefinitionResolver typeDefinitions,
    RenamedCalls renames) : IReachableProgramReducer
{
    private readonly IDelegateTypeRecognizer _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly ICompilerHandledCallClassifier _handledCalls =
        handledCalls ?? throw new ArgumentNullException(nameof(handledCalls));
    private readonly ITypeDefinitionResolver _typeDefinitions =
        typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly RenamedCalls _renames = renames ?? throw new ArgumentNullException(nameof(renames));
    // Each method that has had a call whose targets depend on its receivers, in this round or an earlier one.
    private readonly HashSet<string> _dispatching = new(StringComparer.Ordinal);

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        var named = new List<(int Index, string Site, MethodInstanceModel Called, MethodInstanceModel Target)>();
        _dispatching.UnionWith(program.DispatchCallSites.Values.Where(static site => DependsOnReceivers(site.Declaration))
            .Select(static site => site.Caller));
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName, StringComparer.Ordinal))
        {
            var caller = method.Method.CanonicalName;
            var instructions = method.Body.Instructions;
            named.Clear();
            // Whether a call whose targets depend on its receivers, and that no key of the method's own finds again, stays
            // one: any but a call named for a final method.
            var dispatches = false;
            for (var index = 0; index < instructions.Length; index++)
            {
                // Only calls and virtual function loads dispatch.
                if (instructions[index].Operation is not
                        (CilOperation.CallVirtual or CilOperation.Call or CilOperation.LoadVirtualFunction))
                {
                    continue;
                }
                var site = $"{caller}@{instructions[index].Offset:x8}";
                if (!program.DispatchCallSites.TryGetValue(site, out var model)) continue;
                if (Named(instructions, index, model) is not { } target)
                {
                    dispatches |= !IsOwn(instructions[index]) && DependsOnReceivers(model.Declaration);
                    continue;
                }
                named.Add((index, site, ((CilOperand.MethodInstance)instructions[index].Operand).Value, target));
                dispatches |= !IsOwn(instructions[index]) && !target.Definition.IsFinal;
            }
            ImmutableArray<CilInstruction>.Builder? renamed = null;
            var inlinable = false;
            foreach (var (index, site, called, target) in named)
            {
                if (target.Definition.IsFinal && dispatches) continue;
                inlinable |= target.Definition.IsFinal;
                renamed ??= instructions.ToBuilder();
                renamed[index] = instructions[index] with { Operand = new CilOperand.MethodInstance(target) };
                _renames.Record(caller, instructions[index].Offset, new(site, called.CanonicalName, target.CanonicalName));
            }
            // A body a reduction rewrote is not optimized again unless it asks: one that names a final method asks, so the
            // inliner can take it.
            if (renamed is not null)
            {
                result.Add(caller, method.Body with
                {
                    Instructions = renamed.MoveToImmutable(),
                    OptimizesAgain = method.Body.OptimizesAgain || inlinable,
                });
            }
        }
        return result.ToImmutable();
    }

    // A call the method was read with, not one an inlined body brought (CilInstruction.CallSite).
    private static bool IsOwn(CilInstruction call) => call.CallSite > 0;

    // A dispatched call whose targets may depend on what reaches it: any but a final method's (a call the receiver's type
    // decides, such as an intrinsic's, counts too).
    private static bool DependsOnReceivers(MethodInstanceModel declaration) =>
        !declaration.Definition.IsVirtual || !declaration.Definition.IsFinal;

    // The method a dispatched call names instead of its declaration, if any. A final method with dispatched calls of its
    // own is not: inlining it would move them into the caller.
    private MethodInstanceModel? Named(ImmutableArray<CilInstruction> instructions, int index, DispatchCallSiteModel site)
    {
        if (instructions[index] is not
            {
                Operation: CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var called },
            } ||
            index > 0 && instructions[index - 1].Operation == CilOperation.Constrained ||
            called.Definition.IsStatic || called.DeclaringType.IsValueType || _delegates.Recognize(called.DeclaringType) ||
            !site.RunsOneMethod)
        {
            return null;
        }
        var target = site.Targets[0].Method;
        return !string.Equals(target.CanonicalName, called.CanonicalName, StringComparison.Ordinal) &&
            site.Targets.All(static receiving => !receiving.ReceiverType.IsValueType) && OnlyItsTypeRuns(target) &&
            !(target.Definition.IsFinal && _dispatching.Contains(target.CanonicalName))
            ? target
            : null;
    }

    // A class's virtual method with a managed body that no other type's object runs through a call of it: it is final,
    // or its type is sealed.
    private bool OnlyItsTypeRuns(MethodInstanceModel method) =>
        method.Definition is { IsStatic: false, IsVirtual: true, HasManagedBody: true } definition &&
        !method.DeclaringType.IsValueType && !_handledCalls.Handles(method) &&
        _typeDefinitions.ResolveTypeIdentity(method.DeclaringType) is { IsInterface: false } type &&
        (definition.IsFinal || type.IsSealed);
}
