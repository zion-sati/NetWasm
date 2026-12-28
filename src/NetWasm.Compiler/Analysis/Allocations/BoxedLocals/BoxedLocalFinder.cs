// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// Every store is of a box made right there or of null, and every load goes to a virtual call that takes nothing else and is
// never on null, or to a test for null. The call is of a method the struct has itself: one an interface or a base class has
// gets a box of its own, and what it changes there would be lost. Nor may it hand out a reference into its receiver: each box
// is another object, and the local is one place.
internal sealed class BoxedLocalFinder(
    ICalledMethodResolver calledMethods,
    IReceiverReferenceClassifier references,
    IBoxedStructReader boxes,
    IExactTargetResolver targets,
    INonFallthroughEntryFinder entries,
    ILocalUseReader uses,
    INonNullBodyFlow nonNull) : IBoxedLocalFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IReceiverReferenceClassifier _references = references ?? throw new ArgumentNullException(nameof(references));
    private readonly IBoxedStructReader _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));
    private readonly IExactTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly INonNullBodyFlow _nonNull = nonNull ?? throw new ArgumentNullException(nameof(nonNull));

    public ImmutableArray<BoxedLocal> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method || !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Box)) return [];
        var entered = _entries.Find(body);
        var found = _uses.Read(body)
            .Where(pair => !body.PinnedLocals.Contains(pair.Key) && body.Locals[pair.Key] == CliValueKind.ManagedReference && pair.Value.Addresses.IsEmpty)
            .OrderBy(static pair => pair.Key)
            .Select(pair => Read(body.Instructions, entered, pair.Key, pair.Value)).OfType<BoxedLocal>().ToArray();
        if (found.Length == 0) return [];
        var proven = _nonNull.Solve(body, method).ProvenReceivers.ToHashSet();
        return [.. found.Where(local => local.Calls.All(call => proven.Contains(body.Instructions[call.Load + 1].Offset)))];
    }

    private BoxedLocal? Read(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entered, int local, LocalUses uses)
    {
        var nulls = uses.Stores.Where(store => Follows(store) && instructions[store - 1].Operation == CilOperation.LoadNull).ToImmutableArray();
        var boxed = uses.Stores.Except(nulls).ToArray();
        var types = boxed.Select(store => Follows(store) ? _boxes.Read(instructions[store - 1]) : null).Distinct().ToArray();
        if (types is not [{ } type]) return null;
        var calls = uses.Loads.Where(load => Follows(load + 1)).Select(load => (Load: load, Method: OwnMethod(instructions[load + 1], type)))
            .Where(static call => call.Method is not null).Select(static call => (call.Load, call.Method!)).ToImmutableArray();
        var tests = uses.Loads.Where(load => Follows(load + 1) &&
            instructions[load + 1].Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse).ToImmutableArray();
        return calls.Length + tests.Length == uses.Loads.Length
            ? new(local, type, [.. boxed.Select(static store => store - 1)], [.. nulls.Select(static store => store - 1)], calls, tests)
            : null;

        // The instruction runs only after the one before it.
        bool Follows(int index) => !entered.Contains(instructions[index].Offset);
    }

    private MethodInstanceModel? OwnMethod(CilInstruction instruction, CliTypeIdentity type) =>
        instruction.Operation == CilOperation.CallVirtual &&
        _calledMethods.Resolve(instruction) is { ArgumentCount: 1, Definition.IsVirtual: true } declared && !_references.HandsOut(declared) &&
        _targets.Resolve(declared, type) is { } target && target.DeclaringType.Equals(type)
            ? target
            : null;
}
