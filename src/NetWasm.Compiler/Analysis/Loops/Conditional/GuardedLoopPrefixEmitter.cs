// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseNodes;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Runs a vector's worth of iterations at a time while that many are left, then the rest one by one, in a copy of the loop where
// it has one, else in the loop itself. A search's vector loop ends at the first vector with a match and leaves the counter at
// its first element, so the rest finds the match. Folds take the lanes that match; when an iteration may have thrown, no local
// has changed, and the rest starts where the loop did.
internal sealed class GuardedLoopPrefixEmitter(
    IVectorLoopMethodResolver methods,
    IGuardedLoopEntryEmitter entries,
    ILaneMatchBranchEmitter matches,
    ILaneMaskEmitter masks,
    ILaneFoldEmitter folds,
    ILastIterationCopyEmitter copies,
    IRemainingIterationsEmitter rests) : IGuardedLoopPrefixEmitter
{
    // A target later in the prefix, until its place is known: no prefix is this long.
    private static readonly CilOperand.BranchTarget Done = RenumberedInstructions.Local(int.MaxValue - 1);
    private static readonly CilOperand.BranchTarget Rest = RenumberedInstructions.Local(int.MaxValue - 4);

    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IGuardedLoopEntryEmitter _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILaneMatchBranchEmitter _matches = matches ?? throw new ArgumentNullException(nameof(matches));
    private readonly ILaneMaskEmitter _masks = masks ?? throw new ArgumentNullException(nameof(masks));
    private readonly ILaneFoldEmitter _folds = folds ?? throw new ArgumentNullException(nameof(folds));
    private readonly ILastIterationCopyEmitter _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly IRemainingIterationsEmitter _rests = rests ?? throw new ArgumentNullException(nameof(rests));

    public List<CilInstruction> Emit(
        ConditionalLoop loop,
        GuardedBody body,
        ImmutableArray<CliValueKind>.Builder locals,
        ImmutableArray<CliTypeIdentity>.Builder localTypes,
        out int depth)
    {
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(locals);
        ArgumentNullException.ThrowIfNull(localTypes);
        var code = new ElementwiseVectorCode(_methods, body.Kind, locals, localTypes, loop.Header.Counter);
        var (counter, end) = (loop.Header.Counter, loop.Header.End);
        var scalar = new CilOperand.BranchTarget(loop.Test);
        _entries.Emit(code, loop, body, scalar);
        var conditions = body.Conditions;
        foreach (var condition in conditions)
        {
            code.Hoist(condition.Left);
            code.Hoist(condition.Right);
        }
        ImmutableArray<CilInstruction> match = conditions.Count != 0 && body.Folds.Count == 0 ? _matches.Emit(code, conditions, Done) : [];
        var mask = body.Folds.Count == 0 || conditions.Count == 0 ? -1 : code.NewLocal(code.VectorType);
        var folds = body.Folds.Select(fold => _folds.Emit(code, fold, mask)).ToArray();
        foreach (var fold in folds) code.Emit(fold.Begin);
        var (start, last) = (code.NewLocal(localTypes[counter]), code.NewLocal(localTypes[counter]));
        code.Counter(0);
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(start));
        // The last counter with a vector's worth of iterations left: at least the counter's first value, so no difference wraps.
        code.Emit(end);
        code.Constant(-code.Lanes);
        code.Add(CilOperation.Add);
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(last));

        var head = code.Code.Count;
        code.Emit(match);
        if (mask >= 0)
        {
            _masks.Emit(code, conditions);
            code.Add(CilOperation.StoreLocal, new CilOperand.Index(mask));
        }
        foreach (var fold in folds) code.Emit(fold.Fold);
        code.Counter(code.Lanes);
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(counter));
        code.Counter(0);
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(last));
        code.Add(CilOperation.BranchIfLessThanOrEqualSigned, RenumberedInstructions.Local(head));

        Place(Done);
        foreach (var fold in folds) code.Emit(fold.Test);
        foreach (var fold in folds) code.Emit(fold.End);
        if (body.Copies.Count + body.Aliases.Count != 0)
        {
            // With iterations left, those make the copies.
            code.Counter(0);
            code.Emit(end);
            code.Add(CilOperation.BranchIfLessThanSigned, Rest);
            _copies.Emit(code, body);
        }
        if (code.Code.Any(static instruction => Equals(instruction.Operand, LaneFoldCode.Restart)))
        {
            code.Add(CilOperation.Branch, Rest);
            Place(LaneFoldCode.Restart);
            code.Add(CilOperation.LoadLocal, new CilOperand.Index(start));
            code.Add(CilOperation.StoreLocal, new CilOperand.Index(counter));
        }
        Place(Rest);
        if (loop.Repetition is { } repetition) _rests.Emit(code, repetition, body.ReadTo);
        depth = body.Folds.Select(static fold => Depth(fold.Fold.Value) + 1)
            .Concat(conditions.SelectMany(static compared => (int[])[Depth(compared.Left) + 1, Depth(compared.Right) + 2])).Max() + 8;
        return code.Code;

        // The target is the next instruction.
        void Place(CilOperand.BranchTarget target)
        {
            for (var index = 0; index < code.Code.Count; index++)
            {
                if (Equals(code.Code[index].Operand, target))
                    code.Code[index] = code.Code[index] with { Operand = RenumberedInstructions.Local(code.Code.Count) };
            }
        }
    }
}
