// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseNodes;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The count comes first, so a loop too short for a vector goes to its own code after one test. It is end - counter as a signed
// int, which wraps when the counter starts far above end, where the loop runs no iteration: a counter below end rules that
// out, and is tested unless an array element at the counter itself is, whose bounds do too. The count is then the loop's, less
// than 2^31, so an index that is in bounds at the counter and at end - 1 is in bounds at every iteration between, even one
// whose offset wraps. Each array is not null and passes at both; so does each span index check, and no element of a span is
// at address 0, where the loop's own read throws, unless a test ahead of the loop already showed that.
internal sealed class GuardedLoopEntryEmitter : IGuardedLoopEntryEmitter
{
    public void Emit(ElementwiseVectorCode code, ConditionalLoop loop, GuardedBody body, CilOperand.BranchTarget failure)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(failure);
        var elements = body.Conditions.SelectMany(static condition => Elements(condition.Left).Concat(Elements(condition.Right)))
            .Concat(body.Folds.SelectMany(static fold => Elements(fold.Fold.Value)))
            .Concat(body.Copies.Values)
            .Concat(body.Values.Values.SelectMany(Elements))
            .ToArray();
        var end = loop.Header.End;
        Prepare(loop.Preparation.Bound);
        code.Emit(end);
        code.Counter(0);
        code.Add(CilOperation.Subtract);
        code.Constant(code.Lanes);
        code.Add(CilOperation.BranchIfLessThanSigned, failure);
        Prepare(loop.Preparation.Tests);
        if (!elements.Any(static element => element is { Span: null, Offset: 0 }))
        {
            code.Counter(0);
            code.Emit(end);
            code.Add(CilOperation.BranchIfGreaterThanOrEqualSigned, failure);
        }
        foreach (var array in elements.Where(static element => element.Span is null).GroupBy(static element => (element.Array.Operation, element.Array.Operand)))
        {
            code.Emit([array.First().Array]);
            code.Add(CilOperation.BranchIfFalse, failure);
            foreach (var offset in array.Select(static element => element.Offset).Distinct())
            {
                code.Counter(offset);
                Length(array.First().Array);
                code.Add(CilOperation.BranchIfGreaterThanOrEqualUnsigned, failure);
                Last(offset);
                Length(array.First().Array);
                code.Add(CilOperation.BranchIfGreaterThanOrEqualUnsigned, failure);
            }
        }
        foreach (var check in body.Checks)
        {
            code.Counter(check.Offset);
            code.Constant(0);
            code.Add(CilOperation.BranchIfLessThanSigned, failure);
            Last(check.Offset);
            code.Emit([check.Length]);
            code.Add(CilOperation.BranchIfGreaterThanOrEqualUnsigned, failure);
        }
        foreach (var span in elements.Where(static element => element.Span is not null).GroupBy(static element => (element.Array.Operation, element.Array.Operand)))
        {
            if (span.All(static element => element.Span!.NonZero)) continue;
            var (first, low, high) = (span.First(), span.Min(static element => element.Offset), span.Max(static element => element.Offset));
            NonZeroAddressRange.BranchUnlessNonZero(
                code.Add,
                () =>
                {
                    code.Emit([first.Array]);
                    code.Counter(low);
                    if (first.Span!.Conversion is { } conversion) code.Emit([conversion]);
                    code.Emit([first.Span.Add]);
                },
                () =>
                {
                    Last(high - low);
                    code.Counter(0);
                    code.Add(CilOperation.Subtract);
                },
                first.Type,
                failure);
        }

        void Prepare(ImmutableArray<CilInstruction> preparation) => code.Emit(preparation.Select(instruction =>
            Equals(instruction.Operand, LoopPreparation.Failure) ? instruction with { Operand = failure } : instruction));

        // The last iteration's counter plus offset.
        void Last(int offset)
        {
            code.Emit(end);
            code.Constant(offset - 1);
            code.Add(CilOperation.Add);
        }

        void Length(CilInstruction array)
        {
            code.Emit([array]);
            code.Add(CilOperation.LoadArrayLength);
            code.Add(CilOperation.ConvertInt32);
        }
    }
}
