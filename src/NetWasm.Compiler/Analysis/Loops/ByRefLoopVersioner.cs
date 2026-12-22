// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IByRefLoopVersioner
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// An access through a managed address throws NullReferenceException where its address is 0, so a span loop checks
// each element's address, two instructions per access (a string hash over a span 35% more than without them, an in-place
// prefix sum 87%). A loop entered at its condition, whose counter i (an int or native int local nothing takes the address
// of) it writes once, and whose condition and update a condition reader proves keep the reads' counter values in a range
// (`i < bound` with `i += c` before it, `bound - i >= m` as upstream's unrolled searches count what is left, or
// `i >= m` with `i -= c` as the body's first statement as they count it down, with bounds of constants and locals and
// arguments the loop does not write), reads Unsafe.Add(ref r, i + k), with r a reference the loop does not write, only
// between r's elements lowest + kmin and highest + kmax, where kmin and kmax are the reads' least and greatest k. Ahead
// of the loop a test of that run for each reference and element type (NonZeroAddressRange: the first not 0, the last not
// past the top of the address space, lowest + kmin not negative and, where the index is sign-extended, highest + kmax
// not past int.MaxValue), with the condition's own test (a rising counter's wrap, what is left computed without
// wrapping), picks a copy of the loop whose reads NonZeroAddress marks, so their accesses need no check; where a test
// fails the loop runs as it was and throws where O0 does. The copy is the loop instruction for instruction but for the
// marks, so every level matches O0. It runs before address induction, which then moves both loops' reads onto references
// of their own and keeps the marks. Loops entered only at their condition and within the array versioner's copy budget,
// nops aside; methods with protected regions are left alone, as the null-check proof leaves them. A loop holding loops
// is versioned only where its failed test runs the method's twin (the speed presets), so its copy replaces the nest in
// the function, and only with each loop it holds wholly where its reads see its counter's range, so the counter moves
// once per iteration: an inner loop versioned on its own there tests on every outer iteration, so where its test reads
// only what the outer loop leaves alone and its counter starts at a constant, its reads ride along with the outer
// loop's, tested once ahead of the nest (IndexOfAny's search of each element among the values).
internal sealed class ByRefLoopVersioner(
    IRuntimeIntrinsicRegistry intrinsics,
    IByRefCandidateFinder loops,
    IByRefVersionWriter versions,
    IByRefLoopExitFinder exits,
    ICilSlotLivenessAnalyzer liveness,
    bool enabled) : IByRefLoopVersioner
{
    // The deepest the tests stack values, past what the bound needs.
    private const int TestStack = 6;

    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IByRefCandidateFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IByRefVersionWriter _versions = versions ?? throw new ArgumentNullException(nameof(versions));
    private readonly IByRefLoopExitFinder _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly ICilSlotLivenessAnalyzer _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!enabled || !body.ExceptionRegions.IsEmpty ||
            !instructions.Any(instruction => ByRefInstructions.Intrinsic(_intrinsics, instruction) == RuntimeIntrinsic.UnsafeAdd))
        {
            return body;
        }
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var targets = instructions
            .Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset)
            .ToHashSet();
        var candidates = _loops.Find(body, indices, targets);
        if (candidates.Count == 0) return body;

        // A copy counts with a counter of its own, which it hands back to the loop's on the way to an exit that reads it.
        var liveness = _liveness.Analyze(instructions, indices, candidates.Select(static candidate => (false, candidate.Counter.Counter)));
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        foreach (var candidate in candidates)
        {
            var copyCounter = locals.Count;
            locals.Add(body.Locals[candidate.Counter.Counter]);
            localTypes.Add(body.LocalSignatureTypes[candidate.Counter.Counter]);
            var live = _exits.Find(instructions, indices, candidate.Head, candidate.Back)
                .Where(exit => liveness.IsLive((false, candidate.Counter.Counter), exit))
                .ToHashSet();
            replacements[candidate.Head - 1] = _versions.Write(body, candidate, copyCounter, live, indices, targets);
            // Other ways into the condition reach the tests too, where the jump before the head did.
            var entry = new CilOperand.BranchTarget(instructions[candidate.Head - 1].Offset);
            foreach (var source in candidate.Entries) replacements[source] = [instructions[source] with { Operand = entry }];
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            // A fallback to the twin pushes every argument.
            MaxStack = Math.Max(body.MaxStack + TestStack, body.Method.WasmParameterTypes.Length),
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = localTypes.ToImmutable(),
        };
    }
}
