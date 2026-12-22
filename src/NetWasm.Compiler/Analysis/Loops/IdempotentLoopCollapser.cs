// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A counted loop whose body does the same thing on every iteration runs it
// once. `for (i = K; i < N; i++)` with constants K < N enters its body at least
// once. When the straight-line body reads only what the loop never changes or
// what it wrote earlier in the same iteration, and writes only temporaries and
// blocks (initblk, cpblk, NativeMemory.Fill or NativeMemory.Copy, as
// Unsafe.InitBlock and CopyBlock inline) into locals the loop never reads, each
// later iteration repeats the first. The loop's entry jump and its test then
// go, so the body runs once and falls through to the exit, as LLVM's loop
// deletion leaves it once the repeated writes are hoisted. The counter must be
// unused outside the loop, and cannot step past the bound's range.
internal sealed class IdempotentLoopCollapser(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IBlockWriteOperandReader operands,
    IConstantCountedLoopReader loops,
    ILoopEntryDecider entries,
    ICounterUseDecider counters,
    IBlockWriteEffectReader effects,
    IRepeatedReadDecider reads,
    IRepeatedWriteDecider writes,
    bool enabled) : IIdempotentLoopCollapser
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IBlockWriteOperandReader _operands = operands ?? throw new ArgumentNullException(nameof(operands));
    private readonly IConstantCountedLoopReader _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly ILoopEntryDecider _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ICounterUseDecider _counters = counters ?? throw new ArgumentNullException(nameof(counters));
    private readonly IBlockWriteEffectReader _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IRepeatedReadDecider _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    private readonly IRepeatedWriteDecider _writes = writes ?? throw new ArgumentNullException(nameof(writes));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.ExceptionRegions.IsEmpty ||
            !body.Instructions.Any(instruction => _operands.Read(instruction) is not null))
        {
            return body;
        }

        var instructions = body.Instructions;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        StackSlotProducers? producers = null;
        var rewritten = instructions.ToBuilder();
        var changed = false;
        for (var jump = 0; jump < instructions.Length; jump++)
        {
            // Only a loop of the right shape needs the body's stacks. Its body cannot branch: the effect reader admits no branch.
            if (_loops.Read(instructions, indices, jump) is not { } loop ||
                !_entries.IsEnteredOnlyFromAbove(instructions, loop) ||
                !_counters.IsUsedOnlyToCount(instructions, loop) ||
                _effects.Read(producers ??= Producers(body), loop) is not { } written ||
                !_reads.ReadsTheSame(body, loop) || !_writes.WritesTheSame(body, loop, written))
            {
                continue;
            }

            foreach (var index in new[] { jump, loop.Condition, loop.Condition + 1, loop.Condition + 2 })
            {
                rewritten[index] = instructions[index] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            }
            changed = true;
        }
        return changed ? body with { Instructions = rewritten.ToImmutable() } : body;
    }

    private StackSlotProducers Producers(CilMethodBody body) =>
        new(body, _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks);
}
