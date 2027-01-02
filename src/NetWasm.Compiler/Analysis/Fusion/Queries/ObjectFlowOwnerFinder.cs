// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// The calls of the query and those its object goes to, on the stack or through a local with one store, and on from there for
// as long as a call gives an object back: a query made in one statement is read in another, and a second `foreach` over it
// makes its iterator anew there. A call that two queries go to, as Zip, is both's.
internal sealed class ObjectFlowOwnerFinder(
    ICalledMethodResolver calledMethods,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins,
    ILocalUseReader locals) : IQueryOwnerFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly ILocalUseReader _locals = locals ?? throw new ArgumentNullException(nameof(locals));

    public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body, ImmutableArray<QueryCalls> queries)
    {
        ArgumentNullException.ThrowIfNull(body);
        var flow = new Flow(body.Instructions, _origins.Analyze(_stacks.Validate(_graphs.Build(body))), _locals.Read(body));
        return [.. queries.Select(query => Owners(flow, query))];
    }

    private ImmutableHashSet<int> Owners(Flow flow, QueryCalls query)
    {
        var lines = query.Lines.ToBuilder();
        var reached = Enumerable.Range(0, flow.Instructions.Length).Where(index => query.Calls.Contains(flow.Instructions[index].Offset)).ToHashSet();
        var open = new Stack<int>(reached);
        while (open.TryPop(out var producer))
        {
            foreach (var taker in (flow.Origins.Consumers.GetValueOrDefault(producer) ?? []).Where(reached.Add))
            {
                if (IsCall(flow.Instructions[taker])) lines.Add(flow.Instructions[taker].LineOffset);
                foreach (var next in PassedOnBy(flow, taker)) open.Push(next);
            }
        }
        return lines.ToImmutable();
    }

    // The instructions that push the object again, once the taker has it.
    private ImmutableArray<int> PassedOnBy(Flow flow, int taker) => flow.Instructions[taker] switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } => flow.Locals[local] is { Stores.Length: 1 } uses ? uses.Loads : [],
        { Operation: CilOperation.Duplicate or CilOperation.CastClass or CilOperation.IsInstance } => [taker],
        var call when IsCall(call) && _calledMethods.Resolve(call)?.Signature.ReturnSignatureType.StackKind == CliValueKind.ManagedReference => [taker],
        _ => [],
    };

    private static bool IsCall(CilInstruction instruction) => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual;

    private sealed record Flow(
        ImmutableArray<CilInstruction> Instructions, StackValueOrigins Origins, IReadOnlyDictionary<int, LocalUses> Locals);
}
