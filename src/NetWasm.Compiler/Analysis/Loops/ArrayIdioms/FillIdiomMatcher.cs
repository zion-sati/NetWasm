// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class FillIdiomMatcher : IFillIdiomMatcher
{
    private readonly IArrayLoopMethodResolver _methods;
    private readonly ILoopStartReader _starts;
    private readonly IIterationBoundsProver _bounds;

    public FillIdiomMatcher(IArrayLoopMethodResolver methods, ILoopStartReader starts, IIterationBoundsProver bounds)
    {
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
        _starts = starts ?? throw new ArgumentNullException(nameof(starts));
        _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));
    }

    public IdiomCall? Match(IdiomSite site)
    {
        var instructions = site.Instructions;
        var jump = site.Jump;
        // array[j] = value
        if (site.Store - 3 != jump + 1 ||
            !ArrayLoopInstructions.IsArray(instructions[jump + 1], site.Counter) ||
            !ArrayLoopInstructions.IsCounter(instructions[jump + 2], site.Counter) ||
            !ArrayLoopInstructions.IsValue(instructions[jump + 3], site.Counter, site.Element))
        {
            return null;
        }
        var fill = _bounds.Prove(site.Facts, _starts.Read(instructions, jump, site.Counter, site.Facts), site.Test.End, [instructions[jump + 1]])
            ? "FillInBounds"
            : "Fill";
        return new IdiomCall(
        [
            ArrayLoopInstructions.Copy(instructions[jump + 1]), CounterLoad(site.Counter), .. site.Test.End,
            ArrayLoopInstructions.Copy(instructions[jump + 3]),
            ArrayLoopInstructions.Call(_methods.Resolve(fill, site.Element)), CounterStore(site.Counter),
        ], site.Test.End, site.Test.Branch);
    }

    private static CilInstruction CounterLoad(int counter) => new(0, 1, CilOperation.LoadLocal, new CilOperand.Index(counter));

    private static CilInstruction CounterStore(int counter) => new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(counter));
}
