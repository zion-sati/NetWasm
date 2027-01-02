// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class RangeSlotPlanner(IUntrackedSlotFinder untracked) : IRangeSlotPlanner
{
    // The most slot ranges the states at a method's blocks hold, its reachable blocks times its slots. States share
    // the slots they have in common, but in the worst case that is none, and a method with thousands of both, such as
    // a long else-if chain in Debug IL, where each condition has a local of its own, would take gigabytes; such a
    // method is left unanalyzed, and its branches and checks stay as they are.
    internal const long MaximumSlotRanges = 1 << 24;

    private readonly IUntrackedSlotFinder _untracked = untracked ?? throw new ArgumentNullException(nameof(untracked));

    public RangeSlotPlan? Plan(ControlFlowGraph graph)
    {
        var body = graph.MethodBody;
        var signature = body.MethodInstance?.Signature ?? body.Method.Signature;
        var arguments = signature.ArgumentCount(!body.Method.IsStatic);
        var types = (body.Method.IsStatic ? [] : new CliTypeIdentity?[] { null })
            .Concat(signature.ParameterSignatureTypes.Select(static type => (CliTypeIdentity?)type))
            .Concat(body.LocalSignatureTypes.Select(static type => (CliTypeIdentity?)type))
            .ToArray();
        if ((long)graph.ReachableBlocks.Count * types.Length > MaximumSlotRanges) return null;
        var untrackedSlots = _untracked.Find(body, arguments);
        return new(arguments,
            types.Select((type, slot) => untrackedSlots.Contains(slot) || type is null ? null : Bounds(type)).ToArray());
    }

    // Integers whose stores keep their value, and the small ones a store truncates to their range.
    private static IntegerRange? Bounds(CliTypeIdentity type) => type.CanonicalName switch
    {
        "primitive:i4" or "primitive:u4" => IntegerRange.Int32,
        "primitive:i8" or "primitive:u8" => IntegerRange.Int64,
        "primitive:i1" => new(sbyte.MinValue, sbyte.MaxValue),
        "primitive:u1" or "primitive:bool" => new(byte.MinValue, byte.MaxValue),
        "primitive:i2" => new(short.MinValue, short.MaxValue),
        "primitive:u2" or "primitive:char" => new(ushort.MinValue, ushort.MaxValue),
        _ => null,
    };
}
