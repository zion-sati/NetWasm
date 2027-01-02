// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// Whether a method may leave an address it is given, or one it finds in a ref struct, where it lives on: null when it may
// itself, otherwise the methods it gives one to. What those return stays the method's own.
internal sealed class AddressEscapeReader(
    ICalleeMethodBodyReader bodies,
    IRuntimeIntrinsicRegistry intrinsics,
    IIntrinsicAddressClassifier answered,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IGivenCalleeReader callees,
    IRetypedCarrierFinder retyped,
    ImmutableArray<IAddressEscapeDetector> escapes) : IOwnAnswerReader<AddressedCallee>
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IIntrinsicAddressClassifier _answered = answered ?? throw new ArgumentNullException(nameof(answered));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IGivenCalleeReader _callees = callees ?? throw new ArgumentNullException(nameof(callees));
    private readonly IRetypedCarrierFinder _retyped = retyped ?? throw new ArgumentNullException(nameof(retyped));
    private readonly ImmutableArray<IAddressEscapeDetector> _escapes = escapes.IsDefault ? throw new ArgumentNullException(nameof(escapes)) : escapes;

    public ImmutableArray<AddressedCallee>? Read(AddressedCallee question)
    {
        var callee = question.Callee;
        if (_intrinsics.TryGetIntrinsic(callee.Definition.Key, out _)) return _answered.GivesBack(callee) ? [] : null;
        if (!callee.Definition.HasManagedBody || !_bodies.TryReadMethodBody(callee, out var body) || _retyped.Finds(callee, body)) return null;
        var graph = _graphs.Build(body);
        var producers = new StackSlotProducers(body, _stacks.Validate(graph).InstructionEntryStacks);
        var indices = Enumerable.Range(0, body.Instructions.Length).ToDictionary(index => body.Instructions[index].Offset);
        var given = ImmutableArray.CreateBuilder<AddressedCallee>();
        foreach (var block in graph.ReachableBlocks)
        {
            var instructions = graph.GetBlock(block).Instructions;
            var code = new AddressedCode(question, producers, indices[instructions[0].Offset], instructions);
            for (var index = 0; index < code.Block.Length; index++)
            {
                if (_escapes.Any(escape => escape.Detect(code, index)) || !_callees.TryRead(code, index, out var called)) return null;
                if (called is { } known) given.Add(known);
            }
        }
        return given.ToImmutable();
    }
}
