// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// SpanHelpers.Memmove tests its length at run time before it copies: blocks that overlap through memory.copy, up to 16
// bytes in two chunks, and more through memory.copy, which the speed presets run inline in chunks of up to 128 bytes
// (SmallBlockEmitter). Desktop .NET unrolls a call whose length the JIT knows, up to 128 bytes. Here the length is known
// once inlining has passed a span's length to the call and the span's fields are locals, as in
// `source.AsSpan(0, 16).CopyTo(destination)` or `"true".TryCopyTo(destination)`: a constant or a literal's length,
// behind conversions, sums, products and shifts, locals every store reaching the load gives that value, and a value
// pushed ahead of a branch's arms, as the literal of `"true".TryCopyTo(array)` is ahead of the array's null test. Such a call
// of no more than 128 bytes becomes cpblk, which takes the same operands and copies as memory.copy does, reading every
// chunk before it writes one, so blocks that overlap copy as Memmove copies them; the constant then folds the chunks to
// its own. A length of 1 to 3 bytes stays a call: Memmove copies the first byte with an access that throws at address 0,
// and cpblk checks nothing. From 4 bytes on, Memmove reads and writes unaligned, which checks nothing either. Only where
// the target inlines small blocks: elsewhere cpblk is memory.copy, which the host runs out of line, slower than Memmove's
// own copy of up to 16 bytes.
internal sealed class KnownLengthMemmoveRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    ICalledMethodResolver calledMethods,
    IReachingStores localStores,
    bool enabled) : IMethodRewriteRule
{
    internal const int MaximumLength = 128;

    // The shortest length Memmove copies without a checked access.
    internal const int UncheckedLength = 4;

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IReachingStores _localStores = localStores ?? throw new ArgumentNullException(nameof(localStores));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled)
        {
            return body;
        }
        var instructions = body.Instructions;
        List<int>? calls = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            // A prefix belongs to the instruction it precedes.
            if (IsMemmove(instructions[index]) && (index == 0 || !IsPrefix(instructions[index - 1].Operation)))
            {
                (calls ??= []).Add(index);
            }
        }
        if (calls is null)
        {
            return body;
        }
        var graph = _graphs.Build(body);
        var lengths = KnownLengths.Of(body, graph, _stacks, _localStores, _calledMethods);
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        foreach (var call in calls)
        {
            if (lengths.OnTopAt(call) is not (0 or >= UncheckedLength and <= MaximumLength))
            {
                continue;
            }
            rewritten ??= instructions.ToBuilder();
            rewritten[call] = instructions[call] with { Operation = CilOperation.CopyBlock, Operand = new CilOperand.None() };
        }
        return rewritten is null ? body : body with { Instructions = rewritten.MoveToImmutable() };
    }

    // SpanHelpers.Memmove(ref byte, ref byte, nuint), which Buffer.Memmove calls for elements without references.
    private bool IsMemmove(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is
        {
            DeclaringType.CoreLibFullName: "System.SpanHelpers",
            Definition: { Name: "Memmove", IsStatic: true, GenericArity: 0 },
            Signature.ParameterTypes: [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.NativeInt],
        };

    private static bool IsPrefix(CilOperation operation) =>
        operation is CilOperation.Constrained or CilOperation.Volatile or CilOperation.Readonly or CilOperation.Unaligned;
}
