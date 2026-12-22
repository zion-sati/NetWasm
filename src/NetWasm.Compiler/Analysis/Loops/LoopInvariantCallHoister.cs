// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopInvariantCallHoister
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A loop that calls a pure Math or MathF function of values it does not change,
// such as Burgers' `Math.Pow(nu * dt / dx, 2.0)`, computes the call once ahead
// of its entry jump into a new local and reads the local instead. Pure is
// PureMathCallClassifier's: deterministic, with no effects and no exceptions, so one
// call, even ahead of a loop that runs no iteration, gives every iteration's
// value. The arguments are constants,
// arguments and locals the loop does not write and whose address the method
// never takes, combined by arithmetic that
// cannot throw: no integer division, and calls an enclosing loop already
// moved, now loads of locals no loop writes. This runs before inlining, while the call
// is still a call, so an inlined body cannot leave its branches in the loop and
// the loop stays one straight-line body for the vectorizer.
internal sealed class LoopInvariantCallHoister(
    IPureCallResolver pureCalls,
    IMethodBranchLayoutReader layouts,
    IRoslynLoopFinder loops,
    IBranchLandingCounter landings,
    ILoopCallHoister loopHoister,
    IAddressTakenVariableFinder addressTaken,
    bool enabled) : ILoopInvariantCallHoister
{
    private readonly IPureCallResolver _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IBranchLandingCounter _landings = landings ?? throw new ArgumentNullException(nameof(landings));
    private readonly ILoopCallHoister _loopHoister = loopHoister ?? throw new ArgumentNullException(nameof(loopHoister));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.Instructions.Any(instruction => _pureCalls.Resolve(instruction) is not null))
        {
            return body;
        }

        var state = new CallHoistingState(body, _landings.Count(body.Instructions), _addressTaken.Find(body.Instructions));
        // A loop Roslyn enters through a jump to its test: the body runs from the jump's successor to the backward branch
        // at the test's end. The call's value is computed ahead of the entry jump, so that jump is the loop's only way in.
        foreach (var (jump, _, end) in _loops.Find(_layouts.Read(body)))
        {
            _loopHoister.Hoist(state, jump, end);
        }
        return !state.HasReplacements
            ? body
            : RenumberedInstructions.Splice(body, state.Replacements) with
            {
                Locals = state.Locals.ToImmutable(),
                LocalSignatureTypes = state.LocalTypes.ToImmutable(),
            };
    }
}
