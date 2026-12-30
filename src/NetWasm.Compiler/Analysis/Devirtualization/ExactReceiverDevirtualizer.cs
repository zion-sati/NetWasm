// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization;

// A local that only ever holds the object one allocation created has that
// allocation's exact class, so a virtual or interface call on it reaches one
// implementation, the way .NET's JIT devirtualizes from an allocation. The call
// becomes direct, and since an allocation is never null it needs no null check,
// so the O3 inliner can take the implementation too.
//
// An array's interface methods do not depend on its element type: a receiver
// whose static type is an SZ array reaches the SZArrayHelper method for the
// interface's type argument, as .NET's JIT devirtualizes a foreach over an
// array seen as IEnumerable<T>. That helper is static and takes the array, so
// the direct call keeps callvirt's null check only when the helper reads the
// array's length before anything else; GetEnumerator and Count do. The
// interfaces without a type argument reach the methods of System.Array, whose
// callvirt stays one for its null check but names the one method it can run.
internal sealed class ExactReceiverDevirtualizer(
    ICalledMethodResolver calledMethods,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IControlFlowDominanceAnalyzer dominance,
    IConstrainedReadRecognizer constrainedReads,
    IPushedArrayTypeReader pushedArrays,
    IExactAllocationLocalFinder allocationLocals,
    IArrayLocalFinder arrayLocals,
    IExactReceiverTypeReader receiverTypes,
    IExactTargetResolver targets,
    IArrayMethodResolver arrayMethods,
    bool enabled) : IExactReceiverDevirtualizer
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly IConstrainedReadRecognizer _constrainedReads = constrainedReads ?? throw new ArgumentNullException(nameof(constrainedReads));
    private readonly IPushedArrayTypeReader _pushedArrays = pushedArrays ?? throw new ArgumentNullException(nameof(pushedArrays));
    private readonly IExactAllocationLocalFinder _allocationLocals = allocationLocals ?? throw new ArgumentNullException(nameof(allocationLocals));
    private readonly IArrayLocalFinder _arrayLocals = arrayLocals ?? throw new ArgumentNullException(nameof(arrayLocals));
    private readonly IExactReceiverTypeReader _receiverTypes = receiverTypes ?? throw new ArgumentNullException(nameof(receiverTypes));
    private readonly IExactTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IArrayMethodResolver _arrayMethods = arrayMethods ?? throw new ArgumentNullException(nameof(arrayMethods));

    public CilMethodBody Rewrite(
        CilMethodBody body,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> knownStacks)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(knownStacks);
        var instructions = body.Instructions;
        if (!enabled ||
            !instructions.Any(static instruction => instruction.Operation == CilOperation.CallVirtual) ||
            !instructions.Any(instruction => instruction.Operation == CilOperation.NewObject ||
                _pushedArrays.Read(body, instruction, ImmutableDictionary<int, CliTypeIdentity>.Empty) is not null))
        {
            return body;
        }

        var graph = _graphs.Build(body);
        var entryStacks = knownStacks.Count != 0 ? knownStacks : _stacks.Validate(graph).InstructionEntryStacks;
        var producers = new StackSlotProducers(body, entryStacks);
        // Most receivers are arguments, fields and results, which need none of these.
        var facts = new ReceiverFacts(new(() => _allocationLocals.Find(body, producers)), new(() => _arrayLocals.Find(body, producers)), new(() => Places(graph)));
        var rewritten = instructions.ToBuilder();
        var changed = false;
        for (var index = 1; index < instructions.Length; index++)
        {
            var call = instructions[index];
            var constrained = instructions[index - 1].Operation == CilOperation.Constrained;
            if (call.Operation != CilOperation.CallVirtual ||
                _calledMethods.Resolve(call) is not { Definition.IsStatic: false } declaration ||
                (constrained
                    ? index < 2 || !_constrainedReads.IsRead(instructions, producers, index - 2) ? null : index - 2
                    : entryStacks.TryGetValue(call.Offset, out var stack)
                        ? producers.Find(index, stack.Length - declaration.ArgumentCount)
                        : null) is not { } receiver ||
                _receiverTypes.Read(body, receiver, constrained, facts) is not { } exact)
            {
                continue;
            }
            var direct = _targets.Resolve(declaration, exact);
            if ((direct ?? _arrayMethods.Resolve(declaration, exact)) is not { } implementation) continue;
            if (constrained)
            {
                // A constrained call on a reference type loads the reference from the address.
                rewritten[receiver] = instructions[receiver] with { Operation = CilOperation.LoadLocal };
                rewritten[index - 1] = instructions[index - 1] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            }
            rewritten[index] = call with
            {
                Operation = direct is null ? CilOperation.CallVirtual : CilOperation.Call,
                Operand = new CilOperand.MethodInstance(implementation),
            };
            changed = true;
        }
        return changed ? body with { Instructions = rewritten.ToImmutable() } : body;
    }

    private StorePlaces Places(ControlFlowGraph graph)
    {
        var blocks = new Dictionary<int, int>();
        foreach (var block in graph.Blocks)
        {
            foreach (var instruction in block.Instructions)
            {
                blocks[instruction.Offset] = block.Index;
            }
        }
        return new(blocks, _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks));
    }
}
