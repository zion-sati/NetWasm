// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Counters;

// An iterator that counts in its state, as Take's does from 3 on, reads its count as the state less 3. The state may wrap
// round where the count never does, so what a limit on the count says of the state is lost. Here the local holds the count
// itself. One that is read before any store starts at zero, which no number in the code says, and stays.
internal sealed class CounterRebaser(
    ILocalMethodReader methods,
    INonFallthroughEntryFinder entries,
    ILocalUseReader uses,
    ICounterReader counters,
    IControlFlowGraphBuilder graphs,
    IReachingStores stores) : IMethodRewriteRule
{
    private readonly ILocalMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly ICounterReader _counters = counters ?? throw new ArgumentNullException(nameof(counters));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IReachingStores _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var ints = _methods.Read(body).Ints;
        var entered = _entries.Find(body);
        var found = _uses.Read(body).Where(pair => ints.Contains(pair.Key))
            .Select(pair => (Local: pair.Key, Numbers: _counters.Read(body, entered, pair.Value)))
            .Where(static counter => !counter.Numbers.IsEmpty).ToArray();
        if (found.Length == 0) return body;
        var started = _stores.Resolve(_graphs.Build(body), found.Select(static counter => counter.Local).ToHashSet());
        if (started is null) return body;
        var unset = body.Instructions
            .Where(instruction => started.TryGetValue(instruction.Offset, out var reaching) && reaching.Contains(ReachingStores.Entry))
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value).ToHashSet();
        var numbers = found.Where(counter => !unset.Contains(counter.Local)).SelectMany(static counter => counter.Numbers).ToArray();
        if (numbers.Length == 0) return body;
        var instructions = body.Instructions.ToBuilder();
        foreach (var number in numbers)
        {
            instructions[number.Index] = instructions[number.Index] with { Operand = new CilOperand.ConstantI4(number.Value) };
        }
        return body with { Instructions = instructions.MoveToImmutable() };
    }
}
