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
    public void Validate(CilMethodBody body, int methodEnd) => Validate(body, methodEnd, nestedZones: true);

    // False answers every body by the zone sets, for tests that check the zone tree against them.
    internal static void Validate(CilMethodBody body, int methodEnd, bool nestedZones)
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

        var zones = ExceptionZones.Create(body, CreateZones(body), nestedZones);
        // No region starts inside a filter, as CoreCLR's JIT refuses a protected block within one: a filter is
        // straight-line code to its endfilter, so a try there could only end by throwing.
        foreach (var region in body.ExceptionRegions)
        {
            if (zones.InFilter(region.TryOffset) || zones.InFilter(region.HandlerOffset))
            {
                throw Invalid(body, region.TryOffset, "exception region appears within an exception filter");
            }
        }
        ValidateTransfers(body, zones);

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

    private static void ValidateTransfers(CilMethodBody body, in ExceptionZones zones)
    {
        foreach (var instruction in body.Instructions)
        {
            // Only these instructions and branches depend on the zones around them.
            if (instruction.Operation is not (CilOperation.EndFilter or CilOperation.EndFinally or
                    CilOperation.Rethrow or CilOperation.Return) &&
                instruction.Operand is not CilOperand.BranchTarget)
            {
                continue;
            }
            var source = instruction.Offset;
            if (instruction.Operation == CilOperation.EndFilter && !zones.InFilter(source))
            {
                throw Invalid(
                    body,
                    instruction.Offset,
                    "endfilter appears outside an exception filter");
            }
            if (instruction.Operation == CilOperation.EndFinally && !zones.InFinallyOrFault(source))
            {
                throw Invalid(
                    body,
                    instruction.Offset,
                    "endfinally appears outside a finally or fault handler");
            }
            if (instruction.Operation == CilOperation.Rethrow && !zones.InCatch(source))
            {
                throw Invalid(
                    body,
                    instruction.Offset,
                    "rethrow appears outside a catch handler");
            }
            // A lowered runtime-async method's suspension leaves its protected blocks by returning, running none of
            // their handlers; it never starts in a handler.
            if (instruction.Operation == CilOperation.Return && zones.InAny(source) &&
                !(instruction.Suspends && zones.OnlyInTries(source)))
            {
                throw Invalid(
                    body,
                    instruction.Offset,
                    "return exits a protected exception region");
            }

            foreach (var target in BranchTargets(instruction))
            {
                if (instruction.Operation == CilOperation.Leave)
                {
                    ValidateLeave(body, instruction, zones, target);
                    continue;
                }
                if (zones.Same(source, target))
                {
                    continue;
                }
                // ValidateFilter rejects transfers originating inside a filter,
                // so every transfer reaching this point starts outside one.
                if (zones.InFilter(target))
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
        in ExceptionZones zones,
        int target)
    {
        if (zones.LeavesFilterFinallyOrFault(instruction.Offset, target))
        {
            throw Invalid(
                body,
                instruction.Offset,
                "leave originates in a filter, finally, or fault region");
        }
        // leave exits any number of enclosing blocks, none included, where it is a branch that
        // empties the stack (ECMA-335 III.3.46); it never enters one.
        if (zones.Enters(instruction.Offset, target))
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

    // What the transfer checks ask about the zones around an offset (an instruction's, or a branch target's, which
    // need not start an instruction).
    private readonly struct ExceptionZones
    {
        private readonly NestedZones? _tree;
        private readonly ZoneSets _sets;

        private ExceptionZones(NestedZones? tree, ZoneSets sets) => (_tree, _sets) = (tree, sets);

        // By the zone tree when the zones nest (and nested is true), else by the zone sets.
        public static ExceptionZones Create(CilMethodBody body, ImmutableArray<ExceptionZone> zones, bool nested) =>
            nested && NestedZones.TryCreate(body, zones) is { } tree
                ? new(tree, default)
                : new(null, new ZoneSets(body, zones));

        public bool InAny(int offset) => _tree?.InAny(offset) ?? _sets.InAny(offset);

        public bool InFilter(int offset) => _tree?.InFilter(offset) ?? _sets.InFilter(offset);

        public bool InFinallyOrFault(int offset) => _tree?.InFinallyOrFault(offset) ?? _sets.InFinallyOrFault(offset);

        public bool InCatch(int offset) => _tree?.InCatch(offset) ?? _sets.InCatch(offset);

        // Every zone around the offset, which is inside one, is a try.
        public bool OnlyInTries(int offset) => _tree?.OnlyInTries(offset) ?? _sets.OnlyInTries(offset);

        // The same zones are around both offsets.
        public bool Same(int left, int right) => _tree?.Same(left, right) ?? _sets.Same(left, right);

        // A filter, finally or fault zone around the source is not around the target.
        public bool LeavesFilterFinallyOrFault(int source, int target) =>
            _tree?.LeavesFilterFinallyOrFault(source, target) ?? _sets.LeavesFilterFinallyOrFault(source, target);

        // A zone around the target is not around the source.
        public bool Enters(int source, int target) => _tree?.Enters(source, target) ?? _sets.Enters(source, target);
    }

    // The zones around each offset as sets, for zones that need not nest: a try may overlap another without either
    // holding the other, which Validate leaves to structuring to accept or refuse.
    private readonly struct ZoneSets(CilMethodBody body, ImmutableArray<ExceptionZone> zones)
    {
        private readonly Dictionary<int, ImmutableArray<ExceptionZone>> _index = IndexZones(body, zones);

        public bool InAny(int offset) => At(offset).Length != 0;

        public bool InFilter(int offset) => At(offset).Any(static zone => zone.Kind == ExceptionZoneKind.Filter);

        public bool InFinallyOrFault(int offset) =>
            At(offset).Any(static zone => zone.Kind is ExceptionZoneKind.Finally or ExceptionZoneKind.Fault);

        public bool InCatch(int offset) => At(offset).Any(static zone => zone.Kind == ExceptionZoneKind.Catch);

        public bool OnlyInTries(int offset) => At(offset).All(static zone => zone.Kind == ExceptionZoneKind.Try);

        public bool Same(int left, int right) => SameZones(At(left), At(right));

        public bool LeavesFilterFinallyOrFault(int source, int target)
        {
            var around = At(target);
            return At(source).Any(zone =>
                zone.Kind is ExceptionZoneKind.Filter or ExceptionZoneKind.Finally or ExceptionZoneKind.Fault &&
                !around.Contains(zone));
        }

        public bool Enters(int source, int target)
        {
            var around = At(source);
            return At(target).Any(zone => !around.Contains(zone));
        }

        private ImmutableArray<ExceptionZone> At(int offset) => ZonesAt(_index, zones, offset);
    }

    // The zones as the tree they form when every two either nest or are apart, as ECMA-335 II.19 has a method's
    // protected regions, filters and handlers nest: the zones around an offset are then a chain, the one innermost and
    // the zones holding it, so the zones around two offsets are the same when their innermost zones are, and a zone is
    // around an offset when its range holds it. Built from one sweep over the instructions in offset order with the
    // open zones on a stack; each check is then a lookup instead of a comparison of the zone lists. Null when the zones
    // do not nest so, or a zone starts or ends inside an instruction (which Validate rejects): the sets answer those.
    private readonly struct NestedZones
    {
        private const int None = -1;

        private readonly ImmutableArray<CilInstruction> _instructions;
        private readonly ImmutableArray<ExceptionZone> _zones;
        private readonly int[] _innermost;
        private readonly int[] _parent;
        private readonly ZoneTraits[] _traits;
        // The nearest filter, finally or fault zone at or around each zone, None when there is none.
        private readonly int[] _nearestFilterFinallyOrFault;

        private NestedZones(
            ImmutableArray<CilInstruction> instructions,
            ImmutableArray<ExceptionZone> zones,
            int[] innermost,
            int[] parent,
            ZoneTraits[] traits,
            int[] nearestFilterFinallyOrFault)
        {
            _instructions = instructions;
            _zones = zones;
            _innermost = innermost;
            _parent = parent;
            _traits = traits;
            _nearestFilterFinallyOrFault = nearestFilterFinallyOrFault;
        }

        public static NestedZones? TryCreate(CilMethodBody body, ImmutableArray<ExceptionZone> zones)
        {
            // Outer first: by start, then the longer zone, then the earlier one for equal ranges, which the later
            // one is then inside.
            var order = Enumerable.Range(0, zones.Length).ToArray();
            Array.Sort(order, (left, right) =>
                zones[left].Start != zones[right].Start ? zones[left].Start.CompareTo(zones[right].Start)
                : zones[left].End != zones[right].End ? zones[right].End.CompareTo(zones[left].End)
                : left.CompareTo(right));
            var instructions = body.Instructions;
            var innermost = new int[instructions.Length];
            var parent = new int[zones.Length];
            var traits = new ZoneTraits[zones.Length];
            var nearest = new int[zones.Length];
            // The open zones, each inside the one under it, so their ends never rise toward the top. Validate put every
            // zone's start and end at an instruction or the method's end, so each opens and closes at an instruction.
            var open = new Stack<int>();
            var next = 0;
            for (var index = 0; index < instructions.Length; index++)
            {
                var offset = instructions[index].Offset;
                while (open.TryPeek(out var top) && zones[top].End == offset) open.Pop();
                while (next < order.Length && zones[order[next]].Start == offset)
                {
                    var zone = order[next++];
                    var holder = open.TryPeek(out var top) ? top : None;
                    // A zone that starts inside another and ends past it overlaps it without nesting.
                    if (holder != None && zones[zone].End > zones[holder].End) return null;
                    parent[zone] = holder;
                    var kind = zones[zone].Kind;
                    var outer = holder == None ? ZoneTraits.OnlyTries : traits[holder];
                    traits[zone] = (outer & ~ZoneTraits.OnlyTries) |
                        (kind == ExceptionZoneKind.Try ? outer & ZoneTraits.OnlyTries : 0) |
                        kind switch
                        {
                            ExceptionZoneKind.Filter => ZoneTraits.Filter,
                            ExceptionZoneKind.Catch => ZoneTraits.Catch,
                            ExceptionZoneKind.Finally or ExceptionZoneKind.Fault => ZoneTraits.FinallyOrFault,
                            _ => 0,
                        };
                    nearest[zone] = kind is ExceptionZoneKind.Filter or ExceptionZoneKind.Finally or
                        ExceptionZoneKind.Fault
                        ? zone
                        : holder == None ? None : nearest[holder];
                    open.Push(zone);
                }
                innermost[index] = open.TryPeek(out var inner) ? inner : None;
            }
            return new(instructions, zones, innermost, parent, traits, nearest);
        }

        public bool InAny(int offset) => At(offset) != None;

        public bool InFilter(int offset) => Has(At(offset), ZoneTraits.Filter);

        public bool InFinallyOrFault(int offset) => Has(At(offset), ZoneTraits.FinallyOrFault);

        public bool InCatch(int offset) => Has(At(offset), ZoneTraits.Catch);

        public bool OnlyInTries(int offset) => Has(At(offset), ZoneTraits.OnlyTries);

        public bool Same(int left, int right) => At(left) == At(right);

        // The zones around the source that are not around the target are its innermost zone and those holding it, up to
        // the first that holds the target; one of them is a filter, finally or fault when the nearest such zone is.
        public bool LeavesFilterFinallyOrFault(int source, int target) =>
            At(source) is var zone && zone != None && _nearestFilterFinallyOrFault[zone] is var nearest &&
            nearest != None && !Holds(nearest, target);

        // Every zone around the target holds its innermost one, so they are all around the source when that one is.
        public bool Enters(int source, int target) => At(target) is var zone && zone != None && !Holds(zone, source);

        private bool Has(int zone, ZoneTraits trait) => zone != None && (_traits[zone] & trait) != 0;

        private bool Holds(int zone, int offset) => offset >= _zones[zone].Start && offset < _zones[zone].End;

        // The innermost zone around an offset: the one recorded where an instruction starts there, else (a target
        // inside an instruction, or outside the method) the innermost zone around the instruction it lies in that also
        // holds it, since no zone starts inside an instruction.
        private int At(int offset)
        {
            var index = FirstAtOrAfter(_instructions.AsSpan(), offset);
            if (index < _instructions.Length && _instructions[index].Offset == offset) return _innermost[index];
            if (index == 0) return None;
            var zone = _innermost[index - 1];
            while (zone != None && !Holds(zone, offset)) zone = _parent[zone];
            return zone;
        }
    }

    [Flags]
    private enum ZoneTraits
    {
        // The zone or one around it is of the kind.
        Filter = 1,
        Catch = 2,
        FinallyOrFault = 4,
        // The zone and every zone around it are tries.
        OnlyTries = 8,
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
