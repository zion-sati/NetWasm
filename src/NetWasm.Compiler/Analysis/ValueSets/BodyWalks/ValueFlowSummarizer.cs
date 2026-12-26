// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// One walk of a body's instructions with a symbolic stack, each by the step for its operation (VALUE_SET_REACHABILITY_DESIGN.md,
// 4.1 and 4.2). A value made by an instruction no step follows is any value.
internal sealed class ValueFlowSummarizer(
    IEnumerable<IValueFlowStep> steps,
    IUnknownValueStep unknown,
    ITrackedVariablesFactory variables,
    ICarriedSlotClassifier carried,
    IBlockValueConnector connector) : IValueFlowSummarizer
{
    private readonly Dictionary<CilOperation, IValueFlowStep> _steps = (steps ?? throw new ArgumentNullException(nameof(steps)))
        .SelectMany(static step => step.Operations.Select(operation => (operation, step)))
        .ToDictionary(static pair => pair.operation, static pair => pair.step);
    private readonly IUnknownValueStep _unknown = unknown ?? throw new ArgumentNullException(nameof(unknown));
    private readonly ITrackedVariablesFactory _variables = variables ?? throw new ArgumentNullException(nameof(variables));
    private readonly ICarriedSlotClassifier _carried = carried ?? throw new ArgumentNullException(nameof(carried));
    private readonly IBlockValueConnector _connector = connector ?? throw new ArgumentNullException(nameof(connector));

    public ValueFlowSummary Summarize(ManagedMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var walk = new ValueWalk(body, _variables.Create(body));
        var entries = body.ControlFlow.InstructionEntryStacks;
        foreach (var block in walk.Graph.Blocks)
        {
            // A block nothing reaches has no entry stack.
            if (!entries.TryGetValue(block.StartOffset, out var entry)) continue;
            Enter(walk, block.Index, entry);
            foreach (var instruction in block.Instructions)
            {
                if (entries.TryGetValue(instruction.Offset, out var expected) && expected.Length != walk.Height) Refill(walk, expected.Length);
                if (!_steps.TryGetValue(instruction.Operation, out var step) || !step.Apply(instruction, walk)) _unknown.Apply(instruction, walk);
            }
            walk.Leave();
        }
        _connector.Connect(walk);
        return new([.. walk.Blocks.Select(static parts => parts.Build())]);
    }

    private void Enter(ValueWalk walk, int block, IReadOnlyList<CliValueKind> entry)
    {
        walk.Enter(block);
        for (var slot = 0; slot < entry.Count; slot++)
        {
            walk.Push(!_carried.Classify(entry[slot]) ? ValueSource.Unfollowed
                : walk.Graph.HandlerEntries.Contains(block) ? ValueSource.Any("a handler's exception")
                : ValueSource.Of(new(ValueNodeKind.StackEntry, walk.Method, block, slot)));
        }
    }

    // An instruction whose effect the walk does not know left the stack empty (UnknownValueStep): what is on it is any value.
    private static void Refill(ValueWalk walk, int height)
    {
        while (walk.Height < height) walk.Push(ValueSource.Any("an instruction of unknown effect"));
    }
}
