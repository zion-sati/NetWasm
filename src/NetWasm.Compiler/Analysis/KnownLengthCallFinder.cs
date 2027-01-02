// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The length is known once inlining has passed a span's length to the call and the span's fields are locals, as in
// `source.AsSpan(0, 16).CopyTo(destination)` or `"true".TryCopyTo(destination)`: a constant or a literal's length,
// behind conversions, sums, products and shifts, locals every store reaching the load gives that value, and a value
// pushed ahead of a branch's arms, as the literal of `"true".TryCopyTo(array)` is ahead of the array's null test.
internal sealed class KnownLengthCallFinder(
    IControlFlowGraphBuilder graphs, ICalledMethodResolver calledMethods, IKnownLengthAnalyzer lengths) : IKnownLengthCallFinder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IKnownLengthAnalyzer _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));

    public ImmutableArray<(int Call, long Length)> Find(CilMethodBody body, string name)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(name);
        var instructions = body.Instructions;
        List<int>? calls = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            // A prefix belongs to the instruction it precedes.
            if (Calls(instructions[index], name) && (index == 0 || !IsPrefix(instructions[index - 1].Operation))) (calls ??= []).Add(index);
        }
        if (calls is null) return [];
        var lengths = _lengths.Analyze(body, _graphs.Build(body));
        var found = ImmutableArray.CreateBuilder<(int, long)>();
        foreach (var call in calls)
        {
            if (lengths.OnTopAt(call) is { } length) found.Add((call, length));
        }
        return found.ToImmutable();
    }

    private bool Calls(CilInstruction instruction, string name) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is
        {
            DeclaringType.CoreLibFullName: "System.SpanHelpers",
            Definition: { IsStatic: true, GenericArity: 0 } definition,
            Signature.ParameterTypes: [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.NativeInt],
        } && definition.Name == name;

    private static bool IsPrefix(CilOperation operation) =>
        operation is CilOperation.Constrained or CilOperation.Volatile or CilOperation.Readonly or CilOperation.Unaligned;
}
