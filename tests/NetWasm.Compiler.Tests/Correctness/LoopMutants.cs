// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

// Compilers whose loop passes are wrong on purpose in the methods named Victim. The passes after them, and the proofs, see
// the wrong body as they would see one a defect made.
internal static class LoopMutants
{
    // The copy of a loop whose accesses are all in range runs where the test ahead of it says one is not.
    internal static ICorpusApplicationCompiler UntestedRange { get; } =
        new MutantApplicationCompiler(static (optimizer, _) => Replace<ILoopInvariantSlotVersioner>(optimizer, static pass => new UntestedRanges(pass)));

    // The address that follows a loop's counter moves twice as far as the counter does.
    internal static ICorpusApplicationCompiler DoubledStep { get; } =
        new MutantApplicationCompiler(static (optimizer, _) => Replace<IAddressInductionRewriter>(optimizer, static pass => new DoubledSteps(pass)));

    private static IManagedMethodOptimizer Replace<T>(IManagedMethodOptimizer optimizer, Func<T, T> mutate)
    {
        var field = optimizer.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Single(static field => field.FieldType == typeof(T));
        field.SetValue(optimizer, mutate((T)field.GetValue(optimizer)!));
        return optimizer;
    }

    private sealed class UntestedRanges(ILoopInvariantSlotVersioner inner) : ILoopInvariantSlotVersioner
    {
        public CilMethodBody Rewrite(CilMethodBody body)
        {
            var rewritten = inner.Rewrite(body);
            if (body.Method.Name != "Victim" || ReferenceEquals(rewritten, body)) return rewritten;
            // The range test is the branch just before the jump into the copy.
            var instructions = rewritten.Instructions;
            var test = Enumerable.Range(0, instructions.Length - 1).First(index =>
                instructions[index].Operation == CilOperation.BranchIfTrue && instructions[index + 1].Operation == CilOperation.Branch);
            return rewritten with
            {
                Instructions = instructions.SetItem(test, instructions[test] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() }),
            };
        }
    }

    private sealed class DoubledSteps(IAddressInductionRewriter inner) : IAddressInductionRewriter
    {
        public CilMethodBody Rewrite(CilMethodBody body)
        {
            var rewritten = inner.Rewrite(body);
            if (body.Method.Name != "Victim" || ReferenceEquals(rewritten, body)) return rewritten;
            // p = Unsafe.Add(ref p, step), p a local the pass added.
            var instructions = rewritten.Instructions;
            var step = Enumerable.Range(1, instructions.Length - 1).Single(index =>
                instructions[index].Operand is CilOperand.ConstantI4 && Local(instructions[index - 1]) is { } address &&
                address >= body.Locals.Length &&
                instructions.Skip(index).First(static instruction => instruction.Operation == CilOperation.StoreLocal) is var store &&
                ((CilOperand.Index)store.Operand).Value == address);
            var constant = (CilOperand.ConstantI4)instructions[step].Operand;
            return rewritten with
            {
                Instructions = instructions.SetItem(step, instructions[step] with { Operand = new CilOperand.ConstantI4(constant.Value * 2) }),
            };
        }

        private static int? Local(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } ? local : null;
    }
}
