// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.Requests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

internal sealed class ManagedMethodInliner(
    IManagedInliningResolver resolver,
    IExposedSlotFinder exposedSlots,
    IHeldLocalFinder heldLocals,
    IInliningRequestReaderFactory requests,
    ICallExpander expander,
    IInlinedBodyBuilder bodies) : IManagedMethodInliner
{
    private readonly IManagedInliningResolver _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    private readonly IExposedSlotFinder _exposedSlots = exposedSlots ?? throw new ArgumentNullException(nameof(exposedSlots));
    private readonly IHeldLocalFinder _heldLocals = heldLocals ?? throw new ArgumentNullException(nameof(heldLocals));
    private readonly IInliningRequestReaderFactory _requests = requests ?? throw new ArgumentNullException(nameof(requests));
    private readonly ICallExpander _expander = expander ?? throw new ArgumentNullException(nameof(expander));
    private readonly IInlinedBodyBuilder _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    // Keeps each method far below engine local limits, as .NET's JIT stops inlining into a method once it has 90% of the
    // 1,024 locals it tracks (lvaHaveManyLocals); ManagedInliningBudget bounds its instructions.
    internal const int MaximumLocals = 1024;

    public CilMethodBody Inline(
        MethodInstanceModel caller,
        CilMethodBody body,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
        bool nested = false,
        bool smallOnly = false,
        IReadOnlySet<int>? planned = null)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instructionEntryStacks);
        var budget = ManagedInliningBudget.Of(body);
        var remaining = RemainingInstructions(body);
        var exposed = _exposedSlots.Find(body);
        var method = new InliningCaller(caller, new StackSlotProducers(body, instructionEntryStacks), exposed,
            new(() => _heldLocals.Find(body, exposed.Where(static slot => !slot.IsArgument).Select(static slot => slot.Index))));
        var calls = _requests.Create(method, nested, smallOnly, planned ?? ImmutableHashSet<int>.Empty);
        var output = new InliningOutput(body);
        // Stores that receive a value constructed directly in their local.
        var constructed = new HashSet<int>();
        var maximumInlineStack = 0;
        var changed = false;
        // The methods copied in, with those their own bodies had copied in (InlinedMethods).
        var inlined = body.InlinedMethods.ToBuilder();
        // The members the copied bodies looked up by name: their answers are the caller's now.
        var asked = body.AskedMembers.ToBuilder();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            output.Offsets.Add(instruction.Offset, output.Instructions.Count);
            if (constructed.Contains(index))
            {
                output.Skip(instruction);
                continue;
            }
            if (calls.Read(index) is not { } request || _resolver.Resolve(request) is not { } plan ||
                !budget.Admits(
                    instruction.CallSite,
                    plan,
                    output.Instructions.Instructions + remaining[index] + plan.Instructions,
                    output.Instructions.Count + body.Instructions.Length - index + plan.Body.Instructions.Length) ||
                output.Locals.Count + plan.Method.GetArgumentTypes().Length + plan.Body.Locals.Length + 1 > MaximumLocals ||
                _expander.Expand(method, index, plan, output) is not { } expansion)
            {
                output.Keep(instruction);
                continue;
            }
            if (expansion.ReplacedStore is { } store) constructed.Add(store);
            index = expansion.ConsumedThrough;
            maximumInlineStack = Math.Max(maximumInlineStack, expansion.Stack);
            inlined.Add(plan.Method.CanonicalName);
            inlined.UnionWith(plan.Body.InlinedMethods);
            asked.AddRange(plan.Body.AskedMembers);
            budget.Charge(plan);
            changed = true;
        }
        return !changed ? body : _bodies.Build(body, output) with
        {
            MaxStack = body.MaxStack + maximumInlineStack,
            InlinedMethods = inlined.ToImmutable(),
            AskedMembers = asked.ToImmutable(),
            Inlining = budget.Cost,
        };
    }

    // The instructions from each of the body's on that are not nops.
    private static int[] RemainingInstructions(CilMethodBody body)
    {
        var remaining = new int[body.Instructions.Length + 1];
        for (var index = body.Instructions.Length - 1; index >= 0; index--)
        {
            remaining[index] = remaining[index + 1] + (body.Instructions[index].Operation == CilOperation.Nop ? 0 : 1);
        }
        return remaining;
    }
}
