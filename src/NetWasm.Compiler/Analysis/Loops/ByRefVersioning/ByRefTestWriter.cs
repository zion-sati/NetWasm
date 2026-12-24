// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class ByRefTestWriter : IByRefTestWriter
{
    public void Write(List<CilInstruction> list, CilMethodBody body, ByRefCandidate candidate, CilOperand failure)
    {
        var (_, _, _, loopCondition, _, reads, inners) = candidate;
        var instructions = body.Instructions;
        void Add(CilOperation operation, CilOperand? operand) =>
            list.Add(ByRefInstructions.Instruction(operation, operand ?? new CilOperand.None()));

        // The loop's own reads, then each inner loop's, whose counter starts at its constant.
        var firstTest = true;
        if (reads.Count != 0) Test(loopCondition, reads, null);
        foreach (var inner in inners) Test(inner.Counter, inner.Reads, inner.Initial);

        // The tests of reads whose counter range proves: where the proof does not hold on entry, and each run of reads.
        void Test(ByRefLoopCondition range, List<ByRefRead> tested, int? initial)
        {
            var native = body.Locals[range.Counter] == CliValueKind.NativeInt;
            void Constant(int value)
            {
                Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));
                if (native) Add(CilOperation.ConvertNativeInt, null);
            }
            // What the range pushes, the counter's value on entry being the constant it starts at, where it has one.
            void Pushed(ImmutableArray<CilInstruction> pushed)
            {
                foreach (var instruction in pushed)
                {
                    if (initial is { } start && ByRefInstructions.Key(instruction) is (false, var local) && local == range.Counter) Constant(start);
                    else list.Add(ByRefInstructions.Copy(instruction));
                }
            }
            void LowestBase() => Pushed(range.LowestBase);
            // The least counter value a read sees, plus k: the first read's index for k = kmin.
            void Lowest(int k)
            {
                LowestBase();
                if (range.LowestOffset + k == 0) return;
                Constant(range.LowestOffset + k);
                Add(CilOperation.Add, null);
            }

            // Where the condition's own proof does not hold on entry.
            if (!range.Failure.IsEmpty)
            {
                Pushed(range.Failure);
                if (!firstTest) Add(CilOperation.BitwiseOr, null);
                firstTest = false;
            }
            foreach (var group in tested.Where(static read => !read.Constant).GroupBy(read => (
                ByRefInstructions.Key(instructions[read.Base]),
                ByRefInstructions.Method(instructions[read.Add]).MethodArguments[0].CanonicalName,
                read.Conversion is { } conversion ? instructions[conversion].Operation : CilOperation.Nop,
                ByRefInstructions.Method(instructions[read.Add]).Signature.ParameterTypes[1])))
            {
                var first = group.First();
                var add = instructions[first.Add];
                var element = ByRefInstructions.Method(add).MethodArguments[0];
                var low = group.Min(static read => read.Offset);
                var high = group.Max(static read => read.Offset);
                // lowest + kmin < 0 fails: below it the reads would not be a run from the reference.
                Lowest(low);
                Constant(0);
                Add(CilOperation.CompareLessThanSigned, null);
                if (!firstTest) Add(CilOperation.BitwiseOr, null);
                firstTest = false;
                // An int index the read sign-extends must stay within int: highest + kmax > int.MaxValue fails, which the
                // highest value always passes while its offset plus kmax is at most 0.
                var zeroExtends = first.Conversion is { } widening && instructions[widening].Operation == CilOperation.ConvertNativeUInt;
                if (!native && range.HighestOffset + high > 0 && !zeroExtends)
                {
                    Pushed(range.HighestBase);
                    Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(int.MaxValue - high - range.HighestOffset));
                    Add(CilOperation.CompareGreaterThanSigned, null);
                    Add(CilOperation.BitwiseOr, null);
                }
                NonZeroAddressRange.PushMayHoldZero(
                    Add,
                    () =>
                    {
                        list.Add(ByRefInstructions.Copy(instructions[first.Base]));
                        Lowest(low);
                        if (first.Conversion is { } conversion) list.Add(ByRefInstructions.Copy(instructions[conversion]));
                        list.Add(ByRefInstructions.Copy(add));
                    },
                    () =>
                    {
                        // (highest + kmax) - (lowest + kmin), which an int computes exactly modulo 2^32.
                        Pushed(range.HighestBase);
                        LowestBase();
                        Add(CilOperation.Subtract, null);
                        Constant(range.HighestOffset + high - range.LowestOffset - low);
                        Add(CilOperation.Add, null);
                    },
                    element);
                Add(CilOperation.BitwiseOr, null);
            }
            // A constant read's element is one address wherever the counter is: the copy reads it unchecked where it is
            // not 0 (nor in the element's last bytes below the top of the address space, which a run of one element
            // tests).
            foreach (var group in tested.Where(static read => read.Constant).GroupBy(read => (
                ByRefInstructions.Key(instructions[read.Base]),
                ByRefInstructions.Method(instructions[read.Add]).MethodArguments[0].CanonicalName,
                read.Conversion is { } conversion ? instructions[conversion].Operation : CilOperation.Nop,
                read.Offset)))
            {
                var first = group.First();
                NonZeroAddressRange.PushMayHoldZero(
                    Add,
                    () =>
                    {
                        list.Add(ByRefInstructions.Copy(instructions[first.Base]));
                        Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(first.Offset));
                        if (first.Conversion is { } conversion) list.Add(ByRefInstructions.Copy(instructions[conversion]));
                        list.Add(ByRefInstructions.Copy(instructions[first.Add]));
                    },
                    () => Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                    ByRefInstructions.Method(instructions[first.Add]).MethodArguments[0]);
                Add(CilOperation.BitwiseOr, null);
            }
        }
        // Every test's failure taken together, so the tests branch once.
        Add(CilOperation.BranchIfTrue, failure);
    }
}
