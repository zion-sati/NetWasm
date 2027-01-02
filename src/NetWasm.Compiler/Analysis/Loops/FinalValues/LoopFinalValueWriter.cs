// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

// With n iterations from a counter at c, the counter's values add up to n * c plus or minus 0 + 1 + ... + (n - 1), which
// is n * (n - 1) / 2. That product is taken in 64 bits, which hold it exactly for any n of 32, so that the halving loses
// no bit; every other step wraps at 32 bits as the loop's own adds do. A loop whose first test fails has n = 0, which
// adds nothing to any of them, so nothing branches. The counter's sum is computed once.
internal sealed class LoopFinalValueWriter : ILoopFinalValueWriter
{
    // The iterations, and the counter's sum.
    internal const int LocalCount = 2;

    // The most values the instructions hold on the stack at once.
    internal const int StackDepth = 4;

    public List<CilInstruction> Write(LoopFinalValues values, int firstLocal)
    {
        ArgumentNullException.ThrowIfNull(values);
        var code = new List<CilInstruction>();
        Slot iterations = (false, firstLocal), counterSum = (false, firstLocal + 1);
        void Emit(CilOperation operation, CilOperand? operand = null) =>
            code.Add(new(-1, -1, operation, operand ?? new CilOperand.None()));
        void Constant(int value) => Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));
        void Load(Slot slot) =>
            Emit(slot.IsArgument ? CilOperation.LoadArgument : CilOperation.LoadLocal, new CilOperand.Index(slot.Index));
        void Store(Slot slot) =>
            Emit(slot.IsArgument ? CilOperation.StoreArgument : CilOperation.StoreLocal, new CilOperand.Index(slot.Index));
        void AddProduct(Slot slot, int factor)
        {
            Load(slot);
            Constant(factor);
            Emit(CilOperation.Multiply);
            Emit(CilOperation.Add);
        }

        if (!values.Rises) Load(values.Counter);
        Emit(values.Bound.Operation, values.Bound.Operand);
        if (values.Rises) Load(values.Counter);
        Emit(CilOperation.Subtract);
        if (values.Goes is { } goes)
        {
            Constant(0);
            Load(values.Counter);
            Emit(values.Bound.Operation, values.Bound.Operand);
            Emit(goes);
            Emit(CilOperation.Select);
        }
        Store(iterations);
        if (values.Sums.Any(static sum => sum.PerCounter != 0))
        {
            // Wasm's optimizer finds a start of zero too late to drop the product.
            if (values.Start is { } start) Constant(start);
            else Load(values.Counter);
            if (values.Start != 0)
            {
                Load(iterations);
                Emit(CilOperation.Multiply);
            }
            Load(iterations);
            Emit(CilOperation.ConvertInt64Unsigned);
            Load(iterations);
            Constant(1);
            Emit(CilOperation.Subtract);
            Emit(CilOperation.ConvertInt64Unsigned);
            Emit(CilOperation.Multiply);
            Constant(1);
            Emit(CilOperation.ShiftRightUnsigned);
            Emit(CilOperation.ConvertInt32);
            Emit(values.Rises ? CilOperation.Add : CilOperation.Subtract);
            Store(counterSum);
        }
        foreach (var sum in values.Sums)
        {
            Load(sum.Slot);
            if (sum.PerCounter != 0) AddProduct(counterSum, sum.PerCounter);
            if (sum.PerIteration is not { Coefficients.IsEmpty: true, Constant: 0 })
            {
                Constant(sum.PerIteration.Constant);
                foreach (var (slot, factor) in sum.PerIteration.Coefficients.OrderBy(static pair => pair.Key)) AddProduct(slot, factor);
                Load(iterations);
                Emit(CilOperation.Multiply);
                Emit(CilOperation.Add);
            }
            Store(sum.Slot);
        }
        if (values.CounterRead)
        {
            Load(values.Counter);
            Load(iterations);
            Emit(values.Rises ? CilOperation.Add : CilOperation.Subtract);
            Store(values.Counter);
        }
        return code;
    }
}
