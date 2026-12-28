// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// Forward through the blocks, and through the methods the object is passed to, until no block can have another number. The
// field holds what it did wherever an instruction can throw, and a handler starts with what it held there. Of an exception
// that a catch may let pass, and after a leave that runs a finally, both ways count.
internal sealed class CleanupExitReader(
    IExactArgumentBodyReader bodies, IObjectArgumentUseReader uses, IAccessedFieldReader fields, IControlFlowGraphBuilder graphs,
    INonThrowingInstructionClassifier quiet) : ICleanupExitReader
{
    private readonly IExactArgumentBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IObjectArgumentUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));

    public IReadOnlySet<int?>? Read(MethodInstanceModel method, CliTypeIdentity type, EntityKey field)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(type);
        return Exits(method, new(type, field), [null], []) is { } exits ? exits.Returned.Concat(exits.Thrown).ToHashSet() : null;
    }

    private Ends? Exits(MethodInstanceModel method, Followed followed, HashSet<int?> entry, HashSet<string> callers)
    {
        if (!callers.Add(method.CanonicalName) || _uses.Read(method, 0, followed.Type) is not { IsDefault: false } uses ||
            _bodies.Read(method, 0, followed.Type) is not { } body || body.ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Filter))
        {
            return null;
        }
        var graph = _graphs.Build(body);
        var walk = new Walk(graph,
            uses.Where(static use => use.Kind == ObjectArgumentUseKind.Passed).ToDictionary(use => body.Instructions[use.Call.Call].Offset, static use => use.Call),
            [.. body.ExceptionRegions.OrderBy(static region => region.TryLength)], new HashSet<int?>?[graph.Blocks.Length]);
        Enter(walk, graph.Entry.Index, entry);
        while (walk.Pending.TryPop(out var block))
        {
            if (!Follow(walk, graph.Blocks[block], followed, callers)) return null;
        }
        callers.Remove(method.CanonicalName);
        return walk.Ends;
    }

    // False where the field is out of sight.
    private bool Follow(Walk walk, BasicBlock block, Followed followed, HashSet<string> callers)
    {
        var held = walk.Held[block.Index]!.ToHashSet();
        var code = block.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        for (var index = 0; index < code.Length; index++)
        {
            var instruction = code[index];
            if (walk.Calls.TryGetValue(instruction.Offset, out var call))
            {
                if (call.Constructs || call.Argument != 0 || Exits(call.Method, followed, held, callers) is not { } ends) return false;
                Throw(walk, instruction.Offset, ends.Thrown);
                held = ends.Returned;
                continue;
            }
            var accesses = instruction.Operation is CilOperation.StoreField or CilOperation.LoadFieldAddress && _fields.Read(instruction).Field == followed.Field;
            if (accesses && instruction.Operation == CilOperation.LoadFieldAddress) return false;
            if (!_quiet.Classify(instruction.Operation) && !IsOwnAccess(code, index)) Throw(walk, instruction.Offset, held);
            // Another object's field, for all this can tell, unless the object is right there.
            if (accesses) held = [LoadsObject(code, index - 2) && code[index - 1].Operand is CilOperand.ConstantI4 { Value: var stored } ? stored : null];
        }
        End(walk, block, held);
        return true;
    }

    // An access to a field of the object, which is not null, or one of the ends a method or a handler has.
    private static bool IsOwnAccess(CilInstruction[] code, int index) => code[index].Operation switch
    {
        CilOperation.Return or CilOperation.EndFinally => true,
        CilOperation.LoadField or CilOperation.LoadFieldAddress => LoadsObject(code, index - 1),
        CilOperation.StoreField => LoadsObject(code, index - 2) && code[index - 1].Operation is CilOperation.LoadInt32 or CilOperation.LoadNull,
        CilOperation.InitializeObject => index > 0 && code[index - 1].Operation == CilOperation.LoadFieldAddress && LoadsObject(code, index - 2),
        _ => false,
    };

    private static bool LoadsObject(CilInstruction[] code, int index) =>
        index >= 0 && code[index] is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } };

    private sealed record Followed(CliTypeIdentity Type, EntityKey Field);

    // What the field can hold where the method returns, and where it throws.
    private sealed record Ends(HashSet<int?> Returned, HashSet<int?> Thrown);

    private static void Enter(Walk walk, int block, IEnumerable<int?> values)
    {
        var isNew = walk.Held[block] is null;
        var held = walk.Held[block] ??= [];
        var before = held.Count;
        held.UnionWith(values);
        if (isNew || held.Count > before) walk.Pending.Push(block);
    }

    // An exception from the offset: into the handlers around it, out to the first that is no catch.
    private static void Throw(Walk walk, int offset, HashSet<int?> values)
    {
        foreach (var region in walk.Regions.Where(region => region.Protects(offset)))
        {
            Enter(walk, walk.Graph.GetBlockAtOffset(region.HandlerOffset).Index, values);
            if (region.Kind is not CilExceptionRegionKind.Catch) return;
        }
        walk.Ends.Thrown.UnionWith(values);
    }

    private static void End(Walk walk, BasicBlock block, HashSet<int?> values)
    {
        if (block.Terminator.Operation == CilOperation.Return) walk.Ends.Returned.UnionWith(values);
        if (block.Terminator.Operation == CilOperation.EndFinally) Throw(walk, block.Terminator.Offset, values);
        foreach (var next in walk.Graph.Successors[block.Index].Concat(walk.Graph.FinallySuccessors[block.Index])) Enter(walk, next, values);
    }

    // The method's blocks with what the field can hold at the start of each, null for one not entered yet. Calls: those that
    // take the object, by offset. Regions: innermost first.
    private sealed record Walk(ControlFlowGraph Graph, IReadOnlyDictionary<int, ObjectCall> Calls, CilExceptionRegion[] Regions, HashSet<int?>?[] Held)
    {
        public Stack<int> Pending { get; } = [];

        public Ends Ends { get; } = new([], []);
    }
}
