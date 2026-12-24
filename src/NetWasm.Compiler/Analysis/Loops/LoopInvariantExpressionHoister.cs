// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopInvariantExpressionHoister
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A loop that computes, with branches, a value from values it never changes,
// such as an inlined helper that searches a vector it was given
// (dotnet/performance's SeekUnroll: `foundIndex = FindByte(ref vector)` a
// billion times), computes the value once ahead of its entry jump into a new
// local and reads the local instead. Cranelift already moves branch-free pure
// values out of loops, but not branches, so only an expression with a branch
// of its own moves.
//
// The loop is entered only through that jump, so the value is ready on every
// way in, and the expression runs on every iteration, outside the arms of the
// loop's branches and its handlers, so the loop never pays for one a rare path
// needs. The expression is a run of instructions that leaves one value on the
// stack it began with: constants, and scalar or vector arguments and locals
// the loop does not write and whose address the method never takes, arithmetic, comparisons and
// conversions that cannot throw (no integer division, no checked operations),
// pure calls (Math and MathF functions, vector reinterpretation, and a vector
// element read at a constant index inside the vector), forward branches that
// stay inside the run, and temporaries the run writes before it reads them on
// every path and nothing outside it touches. Such a run gives the same value on
// every iteration and cannot throw, so computing it once, even ahead of a loop
// that runs no iteration, gives every iteration's value.
internal sealed class LoopInvariantExpressionHoister(
    IMethodBranchLayoutReader layouts,
    IRoslynLoopFinder loops,
    IHandlerInstructionFinder handlers,
    ISkippableLoopInstructionFinder skippable,
    IWrittenSlotFinder writtenSlots,
    IInvariantExpressionReader expressions,
    IInvariantExpressionMover mover,
    IAddressTakenVariableFinder addressTaken,
    bool enabled) : ILoopInvariantExpressionHoister
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IHandlerInstructionFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly ISkippableLoopInstructionFinder _skippable = skippable ?? throw new ArgumentNullException(nameof(skippable));
    private readonly IWrittenSlotFinder _writtenSlots = writtenSlots ?? throw new ArgumentNullException(nameof(writtenSlots));
    private readonly IInvariantExpressionReader _expressions = expressions ?? throw new ArgumentNullException(nameof(expressions));
    private readonly IInvariantExpressionMover _mover = mover ?? throw new ArgumentNullException(nameof(mover));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    // The most instructions an expression reads from one start. Each start is read on its own, so without a bound a long
    // run that cannot end as an expression is read again from each of its instructions; with it the work is linear in
    // the loop. An expression longer than this is not moved whole, though a shorter one it starts with can be.
    internal const int MaximumExpressionLength = 1024;

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Branch))
        {
            return body;
        }

        var instructions = body.Instructions;
        var layout = _layouts.Read(body);
        var targets = layout.Targets;
        var landings = Landings.Of(layout.Sources, instructions.Length);
        var nextBranch = NextBranches(instructions, targets);
        var accesses = LocalAccesses.Of(instructions, body.Locals.Length);
        var handlers = _handlers.Find(body);
        var boundaries = body.ExceptionRegions
            .SelectMany(static region => (int?[])
            [
                region.TryOffset, region.TryOffset + region.TryLength,
                region.HandlerOffset, region.HandlerOffset + region.HandlerLength, region.FilterOffset,
            ])
            .OfType<int>()
            .ToHashSet();
        var exposed = _addressTaken.Find(instructions);
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[]? replacements = null;
        var claimed = new HashSet<int>();
        var depth = 0;
        // A loop Roslyn enters through a jump to its test, and only through it: the body runs from the jump's successor
        // to the backward branch at the test's end.
        foreach (var (jump, _, end) in _loops.Find(layout))
        {
            var written = _writtenSlots.Find(instructions, jump + 1, end);
            written.UnionWith(exposed);
            var rare = _skippable.Find(targets, handlers, jump, end);
            var scope = new InvariantExpressionScope(body, targets, written, landings, boundaries, accesses);

            List<CilInstruction>? prefix = null;
            for (var first = jump + 1; first < end;)
            {
                // An expression holds a forward branch, so a start with none before the test's branch begins none.
                if (claimed.Contains(first) || rare[first - jump - 1] || nextBranch[first] >= end ||
                    _expressions.Read(scope, first, Math.Min(end, first + MaximumExpressionLength)) is not { } expression)
                {
                    first++;
                    continue;
                }
                var (last, kind, height) = expression;
                depth = Math.Max(depth, height);
                replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
                prefix ??= [];
                var type = kind switch
                {
                    CliValueKind.I4 => CliTypeIdentity.Primitive("i4", kind),
                    CliValueKind.I8 => CliTypeIdentity.Primitive("i8", kind),
                    CliValueKind.F4 => CliTypeIdentity.Primitive("f4", kind),
                    _ => CliTypeIdentity.Primitive("f8", kind),
                };
                locals.Add(kind);
                localTypes.Add(type);
                var local = locals.Count - 1;
                _mover.Move(prefix, replacements, instructions, targets, first, last, local);
                for (var index = first; index < last; index++) claimed.Add(index);
                first = last;
            }
            if (prefix is not null)
            {
                replacements![jump] = [.. prefix, instructions[jump]];
            }
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with
            {
                // The copies run on whatever the entry jump has on the stack.
                MaxStack = body.MaxStack + depth,
                Locals = locals.ToImmutable(),
                LocalSignatureTypes = localTypes.ToImmutable(),
            };
    }

    // For each instruction, the first forward branch at or after it: Expression counts these, and a run with none is
    // no expression.
    private static int[] NextBranches(ImmutableArray<CilInstruction> instructions, int[] targets)
    {
        var next = new int[instructions.Length + 1];
        next[instructions.Length] = instructions.Length;
        for (var index = instructions.Length - 1; index >= 0; index--)
        {
            next[index] = targets[index] > index && instructions[index].Operation is CilOperation.Branch or
                CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.BranchIfEqual or
                CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
                CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
                CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
                CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
                CilOperation.BranchIfLessThanOrEqualUnsigned
                ? index
                : next[index + 1];
        }
        return next;
    }
}
