// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A state machine keeps where it goes on in a local, as an iterator's MoveNext does once its object's fields are locals,
// and a switch or a chain of comparisons on the local sends it there. Every store of the local is a constant, so each path
// to a test has settled it: a path that ends in `state = k` goes to k's case itself, and the local and its tests go. A
// block entered with two states is copied for each, until the method has `growth` instructions more than it had.
//
// The machine stays as it is when only the result would have a loop entered at two blocks, which Wasm runs through a
// dispatcher that costs what the switch did, or when a protected region would have to be copied.
internal sealed class LocalStateThreader(
    IStateLocalFinder locals,
    IThreadableCodeReader code,
    IStateThreadedMethodReader methods,
    IControlFlowGraphBuilder graphs,
    IStatePathFinder paths,
    IRegionPathVerifier regions,
    IUntestedLoopVerifier untested,
    IStatePathWriter writer,
    ISingleEntryLoopProver loops,
    int growth) : IMethodRewriteRule
{
    private readonly IStateLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IThreadableCodeReader _code = code ?? throw new ArgumentNullException(nameof(code));
    private readonly IStateThreadedMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IStatePathFinder _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IRegionPathVerifier _regions = regions ?? throw new ArgumentNullException(nameof(regions));
    private readonly IUntestedLoopVerifier _untested = untested ?? throw new ArgumentNullException(nameof(untested));
    private readonly IStatePathWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly ISingleEntryLoopProver _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    // Following one machine takes a walk over the whole method, so the number tried keeps the work of a method with a flag
    // for every few instructions in proportion to its size.
    private const int MaximumMachines = 32;

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The proofs are keyed by instruction offset, which threading renumbers.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null) return body;
        var states = _locals.Find(body);
        if (states.IsEmpty) return body;
        // The budget is the method's: each machine may use what the ones before it left or gave back.
        var limit = body.Instructions.Length + growth;
        return states.Take(MaximumMachines).Aggregate(
            _code.Read(_graphs.Build(body)), (code, state) => Thread(code, state, limit) is { } threaded ? _code.Read(threaded) : code).Graph.MethodBody;
    }

    private ControlFlowGraph? Thread(ThreadableCode code, ImmutableArray<int> state, int limit)
    {
        var graph = code.Graph;
        if (_paths.Find(_methods.Read(code, state), limit) is not { } found ||
            !_regions.Verify(graph, found) || !_untested.Verify(graph, found))
        {
            return null;
        }
        var threaded = _writer.Write(graph, found);
        // The branches the layout needs count too.
        if (threaded.Instructions.Length > limit) return null;
        var result = _graphs.Build(threaded);
        return _loops.Prove(result) || !_loops.Prove(graph) ? result : null;
    }
}
