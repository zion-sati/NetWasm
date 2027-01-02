// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// x = checked(x + value), 64-bit: the terms add up as they wrap, and beside them every term's bits, a negative one's
// complemented, are collected. A term is then at most one further from 0 than those bits, a number that is not negative. When
// that times the iterations is at most 2^62, so is every sum of some of the terms, and only an x that started near an end of
// its range may overflow. Otherwise an iteration may have thrown, and the loop runs again from where it started, itself.
internal sealed class CheckedLongLaneFoldEmitter(
    IVectorLoopMethodResolver methods,
    IMatchingLanesEmitter matching,
    ILongSumStartEmitter starts) : ILaneFoldEmitter
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMatchingLanesEmitter _matching = matching ?? throw new ArgumentNullException(nameof(matching));
    private readonly ILongSumStartEmitter _starts = starts ?? throw new ArgumentNullException(nameof(starts));

    public LaneFoldCode Emit(ElementwiseVectorCode code, GuardedFold fold, int mask)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(fold);
        var (value, local) = (fold.Fold.Value, new CilOperand.Index(fold.Fold.Local));
        var (term, sum, bits) = (Vector(), Vector(), Vector());
        var first = new CilOperand.Index(code.NewLocal(Int32));
        var emitted = new EmittedCode(code);
        code.Hoist(value);
        foreach (var vector in (CilOperand.Index[])[sum, bits])
        {
            code.Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(0));
            code.Call(_methods.Resolve(VectorLoopMethod.Broadcast, code.Lane));
            code.Add(CilOperation.StoreLocal, vector);
        }
        code.Counter(0);
        code.Add(CilOperation.StoreLocal, first);
        var begin = emitted.Take();

        _matching.Emit(code, value, mask);
        code.Add(CilOperation.StoreLocal, term);
        code.Add(CilOperation.LoadLocal, sum);
        code.Add(CilOperation.LoadLocal, term);
        Call("op_Addition");
        code.Add(CilOperation.StoreLocal, sum);
        code.Add(CilOperation.LoadLocal, bits);
        code.Add(CilOperation.LoadLocal, term);
        code.Add(CilOperation.LoadLocal, term);
        code.Constant(63);
        Call("op_RightShift");
        Call("op_ExclusiveOr");
        Call("op_BitwiseOr");
        code.Add(CilOperation.StoreLocal, bits);
        var step = emitted.Take();

        // The vector loop ran at least once.
        Bits(0);
        Bits(1);
        code.Add(CilOperation.BitwiseOr);
        code.Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(1L << 62));
        code.Counter(0);
        code.Add(CilOperation.LoadLocal, first);
        code.Add(CilOperation.Subtract);
        code.Add(CilOperation.ConvertInt64);
        code.Add(CilOperation.Divide);
        code.Add(CilOperation.BranchIfGreaterThanOrEqualSigned, LaneFoldCode.Restart);
        _starts.Emit(code, fold.Fold.Local);
        var test = emitted.Take();

        code.Add(CilOperation.LoadLocal, local);
        code.Add(CilOperation.LoadLocal, sum);
        code.Call(_methods.Resolve(VectorLoopMethod.Sum, code.Lane));
        code.Add(CilOperation.Add);
        code.Add(CilOperation.StoreLocal, local);
        return new LaneFoldCode(begin, step, test, emitted.Take());

        CilOperand.Index Vector() => new(code.NewLocal(code.VectorType));

        void Call(string name) => code.Call(_methods.Resolve(new VectorLoopOperator(name), code.Lane));

        void Bits(int lane)
        {
            code.Add(CilOperation.LoadLocal, bits);
            code.Constant(lane);
            code.Call(_methods.Resolve(VectorLoopMethod.GetElement, code.Lane));
        }
    }
}
