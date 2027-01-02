// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// x = checked(x + value * factor), 32-bit: with a factor of 1, the terms that are not negative and those that are add up
// apart, in 64-bit lanes, which hold 2^31 terms of 2^31 without overflowing. Every value x takes on the way lies between x
// plus all the negative terms and x plus all the others, so when both of those fit an int, no iteration threw and x's last
// value is x plus both. Otherwise one may have, and the loop runs again from where it started, itself: it throws at the
// iteration that does, or, when terms of both signs only canceled out, none does.
//
// With another factor the values add up apart and each sum is multiplied once, after the loop. A sum that fits an int, and
// whose product does, bounds each of its values' products, so none of those overflowed; the products then bound x as above.
internal sealed class CheckedLaneFoldEmitter(IVectorLoopMethodResolver methods, IMatchingLanesEmitter matching, IWideLaneSumEmitter sums) : ILaneFoldEmitter
{
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);

    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMatchingLanesEmitter _matching = matching ?? throw new ArgumentNullException(nameof(matching));
    private readonly IWideLaneSumEmitter _sums = sums ?? throw new ArgumentNullException(nameof(sums));

    public LaneFoldCode Emit(ElementwiseVectorCode code, GuardedFold fold, int mask)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(fold);
        var (value, local, factor) = (fold.Fold.Value, new CilOperand.Index(fold.Fold.Local), fold.Factor);
        var (term, part) = (code.NewLocal(code.VectorType), code.NewLocal(code.VectorType));
        var (high, low) = (code.NewLocal(Int64), code.NewLocal(Int64));
        var (positive, negative) = (_sums.Emit(code, part), _sums.Emit(code, part));
        var emitted = new EmittedCode(code);
        code.Hoist(value);
        code.Hoist(new Linear(0, 0));
        code.Emit(positive.Begin);
        code.Emit(negative.Begin);
        var begin = emitted.Take();

        _matching.Emit(code, value, mask);
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(term));
        AddTerms("Max", positive);
        AddTerms("Min", negative);
        var step = emitted.Take();

        // A negative factor makes the lower bound of the values that are not negative.
        Bound(positive, factor < 0 ? low : high, int.MaxValue, CilOperation.BranchIfGreaterThanSigned);
        Bound(negative, factor < 0 ? high : low, int.MinValue, CilOperation.BranchIfLessThanSigned);
        var test = emitted.Take();

        // high + low counts x twice.
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(high));
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(low));
        code.Add(CilOperation.Add);
        code.Add(CilOperation.ConvertInt32);
        code.Add(CilOperation.LoadLocal, local);
        code.Add(CilOperation.Subtract);
        code.Add(CilOperation.StoreLocal, local);
        return new LaneFoldCode(begin, step, test, emitted.Take());

        void AddTerms(string bound, WideLaneSum sum)
        {
            code.Add(CilOperation.LoadLocal, new CilOperand.Index(term));
            code.Value(new Linear(0, 0));
            code.Call(_methods.Resolve(VectorLoopMethod.Binary(bound), code.Lane));
            code.Add(CilOperation.StoreLocal, new CilOperand.Index(part));
            code.Emit(sum.Add);
        }

        void Bound(WideLaneSum sum, int total, long limit, CilOperation passes)
        {
            code.Emit(sum.Push);
            code.Add(CilOperation.StoreLocal, new CilOperand.Index(total));
            if (factor != 1)
            {
                RestartWhen(total, passes, limit);
                code.Add(CilOperation.LoadLocal, new CilOperand.Index(total));
                code.Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(factor));
                code.Add(CilOperation.Multiply);
                code.Add(CilOperation.StoreLocal, new CilOperand.Index(total));
                RestartBeyond(total);
            }
            code.Add(CilOperation.LoadLocal, new CilOperand.Index(total));
            code.Add(CilOperation.LoadLocal, local);
            code.Add(CilOperation.ConvertInt64);
            code.Add(CilOperation.Add);
            code.Add(CilOperation.StoreLocal, new CilOperand.Index(total));
            RestartBeyond(total);
        }

        void RestartBeyond(int total)
        {
            if (total == high) RestartWhen(total, CilOperation.BranchIfGreaterThanSigned, int.MaxValue);
            else RestartWhen(total, CilOperation.BranchIfLessThanSigned, int.MinValue);
        }

        void RestartWhen(int total, CilOperation passes, long limit)
        {
            code.Add(CilOperation.LoadLocal, new CilOperand.Index(total));
            code.Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(limit));
            code.Add(passes, LaneFoldCode.Restart);
        }
    }
}
