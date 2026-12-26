// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal sealed class ExceptionClauseValidator : IExceptionClauseValidator
{
    public void Validate(CilMethodBody body, int methodEnd)
    {
        var boundaries = new InstructionBoundaries(body, methodEnd);
        foreach (var region in body.ExceptionRegions)
        {
            ValidateRange(body, methodEnd, boundaries, region.TryOffset, region.TryLength, "try");
            ValidateRange(body, methodEnd, boundaries, region.HandlerOffset, region.HandlerLength, "handler");
            if (RangesOverlap(
                    region.TryOffset,
                    region.TryOffset + region.TryLength,
                    region.HandlerOffset,
                    region.HandlerOffset + region.HandlerLength))
            {
                throw ExceptionRegionDiagnostics.Invalid(body, region.HandlerOffset, "try and handler ranges overlap");
            }

            switch (region.Kind)
            {
                case CilExceptionRegionKind.Catch:
                    if (region.CatchType is null && region.CatchTypeIdentity is null || region.FilterOffset is not null)
                    {
                        throw ExceptionRegionDiagnostics.Invalid(
                            body,
                            region.HandlerOffset,
                            "catch clause has invalid token or filter offset");
                    }
                    break;
                case CilExceptionRegionKind.Filter:
                    ValidateFilter(body, boundaries, region);
                    break;
                case CilExceptionRegionKind.Finally:
                case CilExceptionRegionKind.Fault:
                    if (region.CatchType is not null || region.CatchTypeIdentity is not null || region.FilterOffset is not null)
                    {
                        throw ExceptionRegionDiagnostics.Invalid(
                            body,
                            region.HandlerOffset,
                            $"{region.Kind.ToString().ToLowerInvariant()} clause has a " +
                            "catch token or filter offset");
                    }
                    ValidateCleanupTerminator(body, region);
                    break;
                default:
                    throw ExceptionRegionDiagnostics.Invalid(body, region.HandlerOffset, "unknown exception region kind");
            }
        }
    }

    private static void ValidateFilter(CilMethodBody body, in InstructionBoundaries boundaries, CilExceptionRegion region)
    {
        if (region.CatchType is not null || region.CatchTypeIdentity is not null || region.FilterOffset is not int filterOffset)
        {
            throw ExceptionRegionDiagnostics.Invalid(
                body,
                region.HandlerOffset,
                "filter clause has invalid token or missing filter offset");
        }
        if (!boundaries.Contains(filterOffset) ||
            filterOffset < body.Instructions[0].Offset ||
            filterOffset >= region.HandlerOffset ||
            filterOffset < region.TryOffset + region.TryLength)
        {
            throw ExceptionRegionDiagnostics.Invalid(body, filterOffset, "filter range is invalid");
        }
        var filter = InstructionsIn(body, filterOffset, region.HandlerOffset);
        if (filter.IsEmpty || filter[^1].Operation != CilOperation.EndFilter)
        {
            throw ExceptionRegionDiagnostics.Invalid(body, filterOffset, "filter must end with endfilter");
        }
        foreach (var instruction in filter)
        {
            if (instruction.Operation is CilOperation.Return or CilOperation.Leave or
                CilOperation.Rethrow or CilOperation.EndFinally)
            {
                throw ExceptionRegionDiagnostics.Invalid(
                    body,
                    instruction.Offset,
                    "filter contains a forbidden control transfer");
            }
            if (instruction.Operand is CilOperand.BranchTarget { Offset: var target } &&
                (target < filterOffset || target >= region.HandlerOffset))
            {
                throw ExceptionRegionDiagnostics.Invalid(
                    body,
                    instruction.Offset,
                    "branch exits an exception filter");
            }
        }
    }

    private static void ValidateCleanupTerminator(CilMethodBody body, CilExceptionRegion region)
    {
        var handler = InstructionsIn(
            body,
            region.HandlerOffset,
            checked(region.HandlerOffset + region.HandlerLength));
        // It may not run on past its end. One that never completes, as `finally { while (true) ... }` left only by an
        // exception, ends as the loop does: with a branch back, or with a nested catch's leave or rethrow.
        if (handler.IsEmpty || handler[^1].Operation is not
                (CilOperation.EndFinally or CilOperation.Throw or CilOperation.Branch or
                    CilOperation.Leave or CilOperation.Rethrow))
        {
            throw ExceptionRegionDiagnostics.Invalid(
                body,
                region.HandlerOffset,
                $"{region.Kind.ToString().ToLowerInvariant()} must end with endfinally");
        }
    }

    private static void ValidateRange(CilMethodBody body, int methodEnd, in InstructionBoundaries boundaries,
        int offset, int length, string name)
    {
        var end = (long)offset + length;
        if (length <= 0 || offset < body.Instructions[0].Offset || end > methodEnd ||
            !boundaries.Contains(offset) || !boundaries.Contains((int)end))
        {
            throw ExceptionRegionDiagnostics.Invalid(body, offset, $"{name} range is invalid");
        }
    }

    // The instructions in [start, end), found by a binary search over their offsets, which increase.
    private static ReadOnlySpan<CilInstruction> InstructionsIn(
        CilMethodBody body,
        int start,
        int end)
    {
        var instructions = body.Instructions.AsSpan();
        var first = CilInstructionSearch.FirstAtOrAfter(instructions, start);
        var last = CilInstructionSearch.FirstAtOrAfter(instructions, end);
        return instructions[first..Math.Max(first, last)];
    }

    private static bool RangesOverlap(
        int leftStart,
        int leftEnd,
        int rightStart,
        int rightEnd) => leftStart < rightEnd && rightStart < leftEnd;

    // Which offsets begin an instruction, plus the method's end: a bitmap over the body.
    private readonly struct InstructionBoundaries
    {
        private readonly bool[] _starts;

        public InstructionBoundaries(CilMethodBody body, int methodEnd)
        {
            _starts = new bool[Math.Max(methodEnd, 0) + 1];
            foreach (var instruction in body.Instructions)
            {
                if ((uint)instruction.Offset < (uint)_starts.Length) _starts[instruction.Offset] = true;
            }
            if (methodEnd >= 0) _starts[methodEnd] = true;
        }

        public bool Contains(int offset) => (uint)offset < (uint)_starts.Length && _starts[offset];
    }
}
