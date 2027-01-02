// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

// Inlined calls and output the expansion tests are given.
internal static class ExpansionShapes
{
    internal static readonly CilInstruction Site = I(7, CilOperation.Call) with { OriginalOffset = 70, CallSite = 5 };

    // `ldc.i4 1; stloc 0; ret` of a caller with one int local, whose callee is not written yet.
    internal static InliningOutput Output() => new(Body([Integer], [I(0, CilOperation.Return)]));

    internal static InlinedCall Inlined(
        ManagedInliningPlan plan, CilInstruction? receiver = null, ConstructedInstance? instance = null, CilInstruction? site = null,
        params (int Argument, CilInstruction Load)[] forwarded) => new(site ?? Site, plan)
        {
            Receiver = receiver,
            Instance = instance,
            Forwarded = forwarded.ToImmutableDictionary(static item => item.Argument, static item => item.Load),
        };

    internal static CilInstruction Made(CilOperation operation, CilOperand? operand = null) =>
        new(-1, -1, operation, operand ?? new CilOperand.None()) { OriginalOffset = 70 };

    internal static CilInstruction[] Written(InliningOutput output) =>
        [.. Enumerable.Range(0, output.Instructions.Count).Select(index => output.Instructions[index].Instruction)];
}
