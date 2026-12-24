// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// The method inlining writes: its locals and instructions so far, and where each of the caller's instructions landed.
internal sealed class InliningOutput(CilMethodBody body)
{
    internal ImmutableArray<CliValueKind>.Builder Locals { get; } = body.Locals.ToBuilder();

    internal ImmutableArray<CliTypeIdentity>.Builder LocalTypes { get; } = body.LocalSignatureTypes.ToBuilder();

    internal ImmutableHashSet<int>.Builder Pinned { get; } = body.PinnedLocals.ToBuilder();

    internal PendingInstructions Instructions { get; } = new(body.Instructions.Length);

    internal Dictionary<int, int> Offsets { get; } = [];

    // Writes one of the caller's instructions as it is.
    internal void Keep(CilInstruction instruction) => Instructions.Add(new(instruction, RemapCallerBranch: true));

    // Leaves a nop in the caller's instruction's place, not written yet.
    internal void Skip(CilInstruction instruction) => Instructions.Add(Nop(instruction));

    // Leaves a nop in the place of a caller's instruction already written.
    internal void Drop(CilInstruction instruction) => Instructions[Offsets[instruction.Offset]] = Nop(instruction);

    // Writes an instruction of the inlined callee, its branches already mapped.
    internal void Add(CilInstruction instruction) => Instructions.Add(new(instruction, RemapCallerBranch: false));

    private static PendingInstruction Nop(CilInstruction instruction) => new(
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() },
        RemapCallerBranch: true);
}
