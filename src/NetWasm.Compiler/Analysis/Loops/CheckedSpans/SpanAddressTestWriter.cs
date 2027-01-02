// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;

namespace NetWasm.Compiler.Analysis.Loops.CheckedSpans;

// One test for every address a loop's check lets through. Each span is tested once, and the loop is entered by one branch.
//
// Why it holds for any address F, length and element size S >= 1, where addresses have W bits, 32 or 64: the check compares
// without a sign, so it lets through the places k < N, N being the length's 32 bits read without a sign. A length below zero
// is a large N, not none. The place k is at F + k * S modulo 2^W. The test compares N, without a sign and in W bits, with
// (2^W - F) / S rounded down, or with 0 where F is 0, and the loop's copy runs only where N is not above that.
// - N = 0: no access runs, so either answer is right. The length less one is then all ones, and one more is 0 in 32 bits and
//   2^32 in 64, where the loop may run as it was.
// - N > 0: the length less one does not go below 0, and one more is N itself, which fits in W bits. F = 0 fails, as N > 0.
//   Else N * S <= 2^W - F, so F + k * S < 2^W for each k < N: no sum wraps, and none is 0, as F is not.
// Only the check for address 0 goes. An access past the end of the memory traps in the copy as in the loop.
internal sealed class SpanAddressTestWriter(IVectorLoopMethodResolver methods) : ISpanAddressTestWriter
{
    // The most that one span's test pushes, and what the ones before it left.
    private const int Stack = 4;

    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public LoopElementRanges Write(ImmutableArray<CheckedSpanAccess> accesses)
    {
        var test = new List<CilInstruction>();
        void Add(CilOperation operation, CilOperand? operand) => test.Add(new(0, 1, operation, operand ?? new CilOperand.None()));
        foreach (var (span, length, element) in accesses.Select(static access => (access.Span, access.Length, access.Element)).Distinct())
        {
            var first = test.Count == 0;
            NonZeroAddressRange.PushMayHoldZero(Add, () => Add(CilOperation.LoadLocal, new CilOperand.Index(span)),
                () =>
                {
                    Add(CilOperation.LoadLocal, new CilOperand.Index(length));
                    Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(1));
                    Add(CilOperation.Subtract, null);
                }, element);
            if (!first) Add(CilOperation.BitwiseOr, null);
        }
        return new([.. test], Stack, [], accesses.ToImmutableDictionary(static access => access.Index, access => ImmutableArray.Create(
            new CilInstruction(0, 1, CilOperation.Call, new CilOperand.MethodInstance(_methods.Resolve(VectorLoopMethod.NonZeroAddress, access.Element))))));
    }
}
