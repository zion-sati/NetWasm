// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

internal sealed class CilExceptionRegionValidator : ICilExceptionRegionValidator
{
    public void Validate(CilMethodBody body, int methodEnd)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.ExceptionRegions.IsEmpty)
        {
            ValidateWithoutRegions(body);
            return;
        }
        var boundaries = new InstructionBoundaries(body, methodEnd);
        foreach (var region in body.ExceptionRegions)
        {
            ValidateRange(region.TryOffset, region.TryLength, "try");
            ValidateRange(region.HandlerOffset, region.HandlerLength, "handler");
            if (RangesOverlap(
                    region.TryOffset,
                    region.TryOffset + region.TryLength,
                    region.HandlerOffset,
                    region.HandlerOffset + region.HandlerLength))
            {
                throw Invalid(body, region.HandlerOffset, "try and handler ranges overlap");
            }

            switch (region.Kind)
            {
                case CilExceptionRegionKind.Catch:
                    if (region.CatchType is null && region.CatchTypeIdentity is null || region.FilterOffset is not null)
                    {
                        throw Invalid(
                            body,
                            region.HandlerOffset,
                            "catch clause has invalid token or filter offset");
                    }
                    break;
                case CilExceptionRegionKind.Filter:
                    ValidateFilter(region);
                    break;
                case CilExceptionRegionKind.Finally:
                case CilExceptionRegionKind.Fault:
                    if (region.CatchType is not null || region.CatchTypeIdentity is not null || region.FilterOffset is not null)
                    {
                        throw Invalid(
                            body,
                            region.HandlerOffset,
                            $"{region.Kind.ToString().ToLowerInvariant()} clause has a " +
                            "catch token or filter offset");
                    }
                    ValidateCleanupTerminator(region);
                    break;
                default:
                    throw Invalid(body, region.HandlerOffset, "unknown exception region kind");
            }
        }

        ValidateTransfers(body, CreateZones(body));

        void ValidateFilter(CilExceptionRegion region)
        {
            if (region.CatchType is not null || region.CatchTypeIdentity is not null || region.FilterOffset is not int filterOffset)
            {
                throw Invalid(
                    body,
                    region.HandlerOffset,
                    "filter clause has invalid token or missing filter offset");
            }
            if (!boundaries.Contains(filterOffset) ||
                filterOffset < body.Instructions[0].Offset ||
                filterOffset >= region.HandlerOffset ||
                filterOffset < region.TryOffset + region.TryLength)
            {
                throw Invalid(body, filterOffset, "filter range is invalid");
            }
            var filter = InstructionsIn(body, filterOffset, region.HandlerOffset);
            if (filter.IsEmpty || filter[^1].Operation != CilOperation.EndFilter)
            {
                throw Invalid(body, filterOffset, "filter must end with endfilter");
            }
            foreach (var instruction in filter)
            {
                if (instruction.Operation is CilOperation.Return or CilOperation.Leave or
                    CilOperation.Rethrow or CilOperation.EndFinally)
                {
                    throw Invalid(
                        body,
                        instruction.Offset,
                        "filter contains a forbidden control transfer");
                }
                foreach (var target in BranchTargets(instruction))
                {
                    if (target < filterOffset || target >= region.HandlerOffset)
                    {
                        throw Invalid(
                            body,
                            instruction.Offset,
                            "branch exits an exception filter");
                    }
                }
            }
        }

        void ValidateCleanupTerminator(CilExceptionRegion region)
        {
            var handler = InstructionsIn(
                body,
                region.HandlerOffset,
                checked(region.HandlerOffset + region.HandlerLength));
            if (handler.IsEmpty || handler[^1].Operation is not
                    (CilOperation.EndFinally or CilOperation.Throw))
            {
                throw Invalid(
                    body,
                    region.HandlerOffset,
                    $"{region.Kind.ToString().ToLowerInvariant()} must end with endfinally");
            }
        }

        void ValidateRange(int offset, int length, string name)
        {
            var end = (long)offset + length;
            if (length <= 0 || offset < body.Instructions[0].Offset || end > methodEnd ||
                !boundaries.Contains(offset) || !boundaries.Contains((int)end))
            {
                throw Invalid(body, offset, $"{name} range is invalid");
            }
        }
    }

    // Without regions there are no zones or filters: the instructions that need one are
    // invalid, and every branch, leave included, stays where it starts.
    private static void ValidateWithoutRegions(CilMethodBody body)
    {
        foreach (var instruction in body.Instructions)
        {
            var message = instruction.Operation switch
            {
                CilOperation.EndFilter => "endfilter appears outside an exception filter",
                CilOperation.EndFinally => "endfinally appears outside a finally or fault handler",
                CilOperation.Rethrow => "rethrow appears outside a catch handler",
                _ => null,
            };
            if (message is not null)
                throw Invalid(body, instruction.Offset, message);
        }
    }

    private static void ValidateTransfers(
        CilMethodBody body,
        ImmutableArray<ExceptionZone> zones)
    {
        var zonesAt = IndexZones(body, zones);
        foreach (var instruction in body.Instructions)
        {
            // Only these instructions and branches depend on the zones around them.
            if (instruction.Operation is not (CilOperation.EndFilter or CilOperation.EndFinally or
                    CilOperation.Rethrow or CilOperation.Return) &&
                instruction.Operand is not CilOperand.BranchTarget)
            {
                continue;
            }
            var sourceZones = ZonesAt(zonesAt, zones, instruction.Offset);
            if (instruction.Operation == CilOperation.EndFilter &&
                !sourceZones.Any(zone => zone.Kind == ExceptionZoneKind.Filter))
            {
                throw Invalid(
                    body,
                    instruction.Offset,
                    "endfilter appears outside an exception filter");
            }
            if (instruction.Operation == CilOperation.EndFinally &&
                !sourceZones.Any(zone => zone.Kind is ExceptionZoneKind.Finally or
                    ExceptionZoneKind.Fault))
            {
                throw Invalid(
                    body,
                    instruction.Offset,
                    "endfinally appears outside a finally or fault handler");
            }
            if (instruction.Operation == CilOperation.Rethrow &&
                !sourceZones.Any(zone => zone.Kind == ExceptionZoneKind.Catch))
            {
                throw Invalid(
                    body,
                    instruction.Offset,
                    "rethrow appears outside a catch handler");
            }
            // A lowered runtime-async method's suspension leaves its protected blocks by returning, running none of
            // their handlers; it never starts in a handler.
            if (instruction.Operation == CilOperation.Return && sourceZones.Length != 0 &&
                !(instruction.Suspends && sourceZones.All(zone => zone.Kind == ExceptionZoneKind.Try)))
            {
                throw Invalid(
                    body,
                    instruction.Offset,
                    "return exits a protected exception region");
            }

            foreach (var target in BranchTargets(instruction))
            {
                var targetZones = ZonesAt(zonesAt, zones, target);
                if (instruction.Operation == CilOperation.Leave)
                {
                    ValidateLeave(body, instruction, sourceZones, targetZones);
                    continue;
                }
                if (SameZones(sourceZones, targetZones))
                {
                    continue;
                }
                // ValidateFilter rejects transfers originating inside a filter,
                // so every transfer reaching this point starts outside one.
                if (targetZones.Any(zone => zone.Kind == ExceptionZoneKind.Filter))
                {
                    throw Invalid(
                        body,
                        instruction.Offset,
                        "branch enters an exception filter");
                }
                throw Invalid(
                    body,
                    instruction.Offset,
                    "branch crosses an exception-region boundary without leave");
            }
        }
    }

    private static void ValidateLeave(
        CilMethodBody body,
        CilInstruction instruction,
        ImmutableArray<ExceptionZone> source,
        ImmutableArray<ExceptionZone> target)
    {
        if (source.Any(zone =>
                (zone.Kind is ExceptionZoneKind.Filter or
                    ExceptionZoneKind.Finally or ExceptionZoneKind.Fault) &&
                !target.Contains(zone)))
        {
            throw Invalid(
                body,
                instruction.Offset,
                "leave originates in a filter, finally, or fault region");
        }
        // leave exits any number of enclosing blocks, none included, where it is a branch that
        // empties the stack (ECMA-335 III.3.46); it never enters one.
        if (target.Any(zone => !source.Contains(zone)))
        {
            throw Invalid(
                body,
                instruction.Offset,
                "leave target does not exit to an enclosing exception region");
        }
    }

    private static ImmutableArray<ExceptionZone> CreateZones(CilMethodBody body)
    {
        var zones = ImmutableArray.CreateBuilder<ExceptionZone>();
        foreach (var tryRange in body.ExceptionRegions
                     .Select(region => (region.TryOffset, region.TryLength))
                     .Distinct())
        {
            zones.Add(new(
                ExceptionZoneKind.Try,
                tryRange.TryOffset,
                checked(tryRange.TryOffset + tryRange.TryLength),
                tryRange.TryOffset,
                tryRange.TryLength));
        }
        for (var index = 0; index < body.ExceptionRegions.Length; index++)
        {
            var region = body.ExceptionRegions[index];
            if (region.FilterOffset is int filterOffset)
            {
                zones.Add(new(
                    ExceptionZoneKind.Filter,
                    filterOffset,
                    region.HandlerOffset,
                    index,
                    0));
            }
            zones.Add(new(
                // Validate has already rejected unknown kinds. The remaining
                // enum values map to handler zone values, with the two catch
                // forms sharing one zone kind.
                (ExceptionZoneKind)(2 + Math.Max(0, (int)region.Kind - 1)),
                region.HandlerOffset,
                checked(region.HandlerOffset + region.HandlerLength),
                index,
                1));
        }
        return zones.ToImmutable();
    }

    // The zones around each instruction, from one sweep over the instructions with the zones open there: a zone opens
    // at its start and closes at its end.
    private static Dictionary<int, ImmutableArray<ExceptionZone>> IndexZones(
        CilMethodBody body,
        ImmutableArray<ExceptionZone> zones)
    {
        var byStart = Enumerable.Range(0, zones.Length).OrderBy(index => zones[index].Start).ToArray();
        var open = new List<int>();
        var next = 0;
        var at = new Dictionary<int, ImmutableArray<ExceptionZone>>(body.Instructions.Length);
        foreach (var instruction in body.Instructions)
        {
            var offset = instruction.Offset;
            open.RemoveAll(index => zones[index].End <= offset);
            while (next < byStart.Length && zones[byStart[next]].Start <= offset)
            {
                if (zones[byStart[next]].End > offset) open.Add(byStart[next]);
                next++;
            }
            at[offset] = open.Count == 0 ? [] : [.. open.Select(index => zones[index])];
        }
        return at;
    }

    // The zones around an offset: from the index where an instruction starts there, else (an invalid target, which
    // the checks that follow report) by a scan of the zones.
    private static ImmutableArray<ExceptionZone> ZonesAt(
        Dictionary<int, ImmutableArray<ExceptionZone>> index,
        ImmutableArray<ExceptionZone> zones,
        int offset) => index.TryGetValue(offset, out var at) ? at : ZonesAt(zones, offset);

    private static ImmutableArray<ExceptionZone> ZonesAt(
        ImmutableArray<ExceptionZone> zones,
        int offset)
    {
        var count = 0;
        foreach (var zone in zones)
        {
            if (offset >= zone.Start && offset < zone.End) count++;
        }
        if (count == 0) return [];
        var builder = ImmutableArray.CreateBuilder<ExceptionZone>(count);
        foreach (var zone in zones)
        {
            if (offset >= zone.Start && offset < zone.End) builder.Add(zone);
        }
        return builder.MoveToImmutable();
    }

    private static bool SameZones(
        ImmutableArray<ExceptionZone> left,
        ImmutableArray<ExceptionZone> right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        foreach (var zone in left)
        {
            if (!right.Any(candidate =>
                    candidate.Kind == zone.Kind &&
                    candidate.Start == zone.Start &&
                    candidate.End == zone.End &&
                    candidate.Identity == zone.Identity &&
                    candidate.Part == zone.Part))
            {
                return false;
            }
        }
        return true;
    }

    private static ImmutableArray<int> BranchTargets(CilInstruction instruction) =>
        instruction.Operand switch
        {
            CilOperand.BranchTarget target => [target.Offset],
            _ => [],
        };

    // The instructions in [start, end), found by a binary search over their offsets, which increase.
    private static ReadOnlySpan<CilInstruction> InstructionsIn(
        CilMethodBody body,
        int start,
        int end)
    {
        var instructions = body.Instructions.AsSpan();
        var first = FirstAtOrAfter(instructions, start);
        var last = FirstAtOrAfter(instructions, end);
        return instructions[first..Math.Max(first, last)];
    }

    private static int FirstAtOrAfter(ReadOnlySpan<CilInstruction> instructions, int offset)
    {
        var low = 0;
        var high = instructions.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (instructions[middle].Offset < offset) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    private static bool RangesOverlap(
        int leftStart,
        int leftEnd,
        int rightStart,
        int rightEnd) => leftStart < rightEnd && rightStart < leftEnd;

    private static CompilerException Invalid(
        CilMethodBody body,
        int offset,
        string message) => new(
        new CompilerDiagnostic(
            DiagnosticCode.InvalidCil,
            message,
            body.Method.Name,
            offset));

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

    private enum ExceptionZoneKind
    {
        Try,
        Filter,
        Catch,
        Finally,
        Fault,
    }

    private readonly record struct ExceptionZone(
        ExceptionZoneKind Kind,
        int Start,
        int End,
        int Identity,
        int Part);
}
