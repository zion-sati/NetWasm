// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Of the methods an instruction is sure to call: a call of a virtual method through callvirt may reach another, unless it is
// final. A call whose object the next one takes belongs with it, as in a chain of operators, where only the last one's object
// is used here. The object waits on the stack while the next call's other arguments are made, across the branches of a
// delegate that is made once.
internal sealed class ObjectFactoryCallFinder(
    ICalledMethodResolver calledMethods,
    IObjectFactoryClassifier factories,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins) : IObjectFactoryCallFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IObjectFactoryClassifier _factories = factories ?? throw new ArgumentNullException(nameof(factories));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));

    public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var calls = Enumerable.Range(0, instructions.Length).Where(index => StandsAlone(instructions, index) && IsFactoryCall(instructions[index])).ToArray();
        if (calls.Length < 2) return [.. calls.Select(call => ImmutableHashSet.Create(instructions[call].Offset))];

        var origins = _origins.Analyze(_stacks.Validate(_graphs.Build(body)));
        // Each call's group, filled from the last call back, so a call's consumer has its group already.
        var groups = new SortedDictionary<int, ImmutableHashSet<int>.Builder>();
        var groupOf = new Dictionary<int, int>();
        foreach (var call in calls.Reverse())
        {
            var last = origins.ConsumersOf(call) is { Count: 1 } consumers && groupOf.TryGetValue(consumers.Single(), out var known)
                ? known
                : call;
            groupOf.Add(call, last);
            if (!groups.TryGetValue(last, out var group)) groups.Add(last, group = ImmutableHashSet.CreateBuilder<int>());
            group.Add(instructions[call].Offset);
        }

        return [.. groups.Values.Select(static group => group.ToImmutable())];
    }

    // Nothing may come between a call and its prefix, which passes the receiver by address, or the request that is for it.
    private static bool StandsAlone(ImmutableArray<CilInstruction> instructions, int index) =>
        CilPrefixes.FirstOf(instructions, index) == index && !(index > 0 && RuntimeAsyncVirtualRequest.Is(instructions[index - 1]));

    private bool IsFactoryCall(CilInstruction instruction) =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual && _calledMethods.Resolve(instruction) is { } method &&
        (instruction.Operation == CilOperation.Call || method is { Definition: { IsVirtual: false } or { IsFinal: true }, DeclaringType.IsValueType: false }) &&
        _factories.Makes(method);
}
