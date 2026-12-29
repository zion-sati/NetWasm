// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Analysis.Loops.SpanLengths;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A counted loop over elements with conditions runs a Vector128 of iterations at a time ahead of the loop itself: a search,
// whose first match leaves the loop, and folds only matching iterations make, such as a count or the sum of some elements.
// Several conditions all hold in a match, and each is tested for every element, whatever those ahead of it say.
// ElementwiseLoopVectorizer takes the loops whose iterations all do the same. The condition and the folded values are pure and
// lane-wise, over 32-bit and 64-bit integers, float or double elements for a search and 32-bit ones for a fold, and nothing
// stores, so an iteration can only throw at an element's access, which the entry checks rule out, or at a checked addition. A
// vector reads elements no iteration may get to, so where only a reference leads to one, its span's length must be known.
//
// A loop that never has as many iterations as a vector holds stays as it is. Any other stays too, and runs where it has fewer
// or an entry check fails. The rest of the iterations behind the vectors, the vector with a search's first match, and all of
// them when an addition may have overflowed run in a copy without checks or, for a loop tested at its top, in the loop.
internal sealed class ConditionalLoopVectorizer(
    ILoopEntryBranchWriter loopEntries,
    IReadOnlyList<IConditionalLoopReader> loops,
    IGuardedBodyReader bodies,
    ISpanLengthsFactory spanLengths,
    IUncertainReadChecker reads,
    IGuardedLoopPrefixEmitter prefixes,
    IIterationValuesFactory iterationValues,
    IIterationLimitReaderFactory limits,
    bool enabled) : IConditionalLoopVectorizer
{
    private readonly ILoopEntryBranchWriter _loopEntries = loopEntries ?? throw new ArgumentNullException(nameof(loopEntries));
    private readonly IReadOnlyList<IConditionalLoopReader> _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IGuardedBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly ISpanLengthsFactory _spanLengths = spanLengths ?? throw new ArgumentNullException(nameof(spanLengths));
    private readonly IUncertainReadChecker _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    private readonly IGuardedLoopPrefixEmitter _prefixes = prefixes ?? throw new ArgumentNullException(nameof(prefixes));
    private readonly IIterationValuesFactory _iterationValues = iterationValues ?? throw new ArgumentNullException(nameof(iterationValues));
    private readonly IIterationLimitReaderFactory _limits = limits ?? throw new ArgumentNullException(nameof(limits));

    public CilMethodBody Rewrite(CilMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!enabled || !method.Instructions.Any(static instruction => instruction.Operation is CilOperation.LoadArrayElement or CilOperation.LoadObject))
        {
            return method;
        }

        var (body, written) = _loopEntries.Write(method);
        var instructions = body.Instructions;
        var entries = new BranchEntries(
            Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset),
            instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.BranchTarget>().CountBy(static target => target.Offset).ToDictionary(),
            instructions.Where(static instruction => instruction.Operation == CilOperation.LoadLocal)
                .CountBy(static load => ((CilOperand.Index)load.Operand).Value).ToDictionary(),
            written);
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        var values = _iterationValues.Create(body, entries.Indices);
        var limits = _limits.Create(body);
        var lengths = _spanLengths.Create(body);
        List<CilInstruction>[]? replacements = null;
        var depth = 0;
        for (var jump = 0; jump < instructions.Length; jump++)
        {
            if (instructions[jump].Operation != CilOperation.Branch) continue;
            foreach (var reader in _loops)
            {
                if (reader.Read(body, entries, jump, locals.Count) is not { } loop || _bodies.Read(loop.Header, body.Locals) is not { } read ||
                    _reads.Check(read, lengths) is not { } guarded ||
                    !values.Hold(guarded.Values, entries.Indices[loop.Test]) || limits.Read(jump, entries.Indices[loop.Test]) < ElementwiseCil.Lanes(guarded.Kind))
                {
                    continue;
                }
                locals.AddRange(loop.Preparation.Locals.Select(static type => type.StackKind));
                localTypes.AddRange(loop.Preparation.Locals);
                replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
                replacements[jump] = [.. _prefixes.Emit(loop, guarded, locals, localTypes, out var loopDepth), instructions[jump]];
                depth = Math.Max(depth, loopDepth);
                break;
            }
        }
        return replacements is null
            ? method
            : RenumberedInstructions.Splice(body, replacements) with
            {
                MaxStack = body.MaxStack + depth,
                Locals = locals.ToImmutable(),
                LocalSignatureTypes = localTypes.ToImmutable(),
            };
    }
}
