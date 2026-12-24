// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class CopyIdiomMatcher : ICopyIdiomMatcher
{
    private readonly IArrayLoopMethodResolver _methods;
    private readonly ILoopStartReader _starts;
    private readonly IIterationBoundsProver _bounds;

    public CopyIdiomMatcher(IArrayLoopMethodResolver methods, ILoopStartReader starts, IIterationBoundsProver bounds)
    {
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
        _starts = starts ?? throw new ArgumentNullException(nameof(starts));
        _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));
    }

    public IdiomCall? Match(IdiomSite site)
    {
        var instructions = site.Instructions;
        var jump = site.Jump;
        // destination[j] = source[j]
        if (site.Store - 5 != jump + 1 ||
            !ArrayLoopInstructions.IsArray(instructions[jump + 1], site.Counter) ||
            !ArrayLoopInstructions.IsCounter(instructions[jump + 2], site.Counter) ||
            !ArrayLoopInstructions.IsArray(instructions[jump + 3], site.Counter) ||
            !ArrayLoopInstructions.IsCounter(instructions[jump + 4], site.Counter) ||
            instructions[jump + 5] is not { Operation: CilOperation.LoadArrayElement, Operand: CilOperand.TypeIdentity { Value: var loaded } } ||
            !ArrayLoopInstructions.IsPrimitive(loaded) || loaded.StackKind != site.Element.StackKind ||
            PrimitiveElements.Size(loaded) is not { } size || PrimitiveElements.Size(site.Element) != size)
        {
            return null;
        }
        var copy = _bounds.Prove(
            site.Facts, _starts.Read(instructions, jump, site.Counter, site.Facts), site.Test.End, [instructions[jump + 1], instructions[jump + 3]])
            ? "CopyInBounds"
            : "Copy";
        return new IdiomCall(
        [
            ArrayLoopInstructions.Copy(instructions[jump + 1]), ArrayLoopInstructions.Copy(instructions[jump + 3]),
            new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(site.Counter)), .. site.Test.End,
            ArrayLoopInstructions.Call(_methods.Resolve(copy, site.Element)),
            new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(site.Counter)),
        ], site.Test.End, site.Test.Branch);
    }
}
