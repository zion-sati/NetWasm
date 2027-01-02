// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The methods a rectangular array has of its own are no code of the app, though its assembly names them: they read and write elements.
internal sealed class InitialValueCodeReader(
    IMethodBodyReader bodies,
    IMethodRewriteRule arrayMethods,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IPushedValueCounter pushes,
    IStackSlotOriginAnalyzer origins,
    ILiveObjectFinder liveObjects) : IInitialValueCodeReader
{
    private readonly IMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IMethodRewriteRule _arrayMethods = arrayMethods ?? throw new ArgumentNullException(nameof(arrayMethods));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IPushedValueCounter _pushes = pushes ?? throw new ArgumentNullException(nameof(pushes));
    private readonly IStackSlotOriginAnalyzer _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly ILiveObjectFinder _liveObjects = liveObjects ?? throw new ArgumentNullException(nameof(liveObjects));

    public InitialValueCode Read(MethodDefinitionModel constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        var body = _arrayMethods.Rewrite(_bodies.ReadMethodBody(constructor));
        var validated = _stacks.Validate(_graphs.Build(body));
        var origins = _origins.Analyze(validated);
        var code = new InitialValueCode(body.Instructions, [.. body.Instructions.Select((_, index) =>
            Inputs(validated.InstructionEntryStacks, body.Instructions, index, origins))]);
        return code with { LiveObjects = _liveObjects.Find(code) };
    }

    // The stack the next instruction starts with, less what this one pushes, is what this one left alone. One that ends a block takes a value at most, and none is of interest here.
    private ImmutableArray<InitialValueInput> Inputs(StackDictionary stacks, ImmutableArray<CilInstruction> code, int index, StackSlotOrigins origins)
    {
        var offset = code[index].Offset;
        if (!stacks.TryGetValue(offset, out var entry)) return [];
        var after = index + 1 < code.Length && stacks.TryGetValue(code[index + 1].Offset, out var next) ? next.Length : 0;
        var first = Math.Clamp(after - _pushes.Count(code[index]), 0, entry.Length);
        return [.. Enumerable.Range(first, entry.Length - first).Select(slot => new InitialValueInput(origins.Producer(offset, slot), entry[slot]))];
    }
}
