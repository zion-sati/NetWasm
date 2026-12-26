// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets;

internal sealed class ValueSetRunReporter(IWithheldArmFinder arms) : IValueSetRunReporter
{
    private readonly IWithheldArmFinder _arms = arms ?? throw new ArgumentNullException(nameof(arms));

    public ValueSetRun Report(string follows, ValueFlowResult found, ImmutableArray<ManagedMethodBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(found);
        ImmutableArray<ValueFlowMethod> methods =
            [.. found.Methods.OrderBy(static method => method.Body.Method.CanonicalName, StringComparer.Ordinal)];
        var reached = methods.Select(static method => method.Body.Method.CanonicalName).ToHashSet(StringComparer.Ordinal);
        return new(follows, reached.Count, Count(methods, runs: true), Count(methods, runs: false),
            found.Graph.NodeCount, found.Graph.EdgeCount, Fields(methods, found.Graph), Arms(methods, found.Graph),
            [.. bodies.Select(static body => body.Method.CanonicalName).Where(name => !reached.Contains(name)).Order(StringComparer.Ordinal)]);
    }

    private static long Count(ImmutableArray<ValueFlowMethod> methods, bool runs) => methods.Sum(method =>
        method.Body.ControlFlow.Graph.Blocks.Sum(block => (long)block.Instructions.Count(instruction =>
            instruction.Operation != CilOperation.Nop && method.Reaches(block.Index, instruction.Offset) == runs)));

    // The integers' fields running code uses, and of the many reference fields those that are never anything but null.
    private static ImmutableArray<ValueSetField> Fields(ImmutableArray<ValueFlowMethod> methods, ValueFlowGraph graph)
    {
        var fields = new SortedDictionary<string, ValueNodeKey>(StringComparer.Ordinal);
        foreach (var field in methods.SelectMany(static method => method.Summary.Blocks.SelectMany((block, index) =>
                     block.Parts.Where(part => method.Runs[index] && (method.Waiting[index] is null ||
                         part.Ending is { } ending && method.Reaches(index, ending.Offset))))).SelectMany(static part => part.Fields))
        {
            if (field.Definition.FieldType == CliValueKind.I4 || graph.Values(field.Node) == ValueSet.Zero)
                fields.TryAdd($"{field.DeclaringType.CanonicalName}.{field.Definition.Name}", field.Node);
        }
        return [.. fields.Select(pair => new ValueSetField(pair.Key,
            graph.Values(pair.Value) + (graph.Cause(pair.Value) is { } cause ? $": {cause}" : "")))];
    }

    private ImmutableArray<ValueSetArm> Arms(ImmutableArray<ValueFlowMethod> methods, ValueFlowGraph graph) =>
    [
        .. methods.SelectMany(method => _arms.Find(method, graph).Select(arm => new ValueSetArm(method.Body.Method.CanonicalName,
            arm.Branch, arm.Target, arm.Arriving.ToString(), arm.Accepted.ToString()))),
    ];
}
