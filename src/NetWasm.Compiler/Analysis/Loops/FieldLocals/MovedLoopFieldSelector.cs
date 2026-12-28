// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.RareBlocks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// An object keeps every store, so with the call that changes its fields still in the loop the locals are more work than they
// save. Only loops whose rare block then goes behind them get them. A field's local comes after the body's own, in the order
// of the fields (ILoopFieldWriter), and tells which loop the loads are of.
internal sealed class MovedLoopFieldSelector(ILoopFieldWriter writer, IRareBlockLoopFinder moved) : ILoopFieldSelector
{
    private readonly ILoopFieldWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IRareBlockLoopFinder _moved = moved ?? throw new ArgumentNullException(nameof(moved));

    public IReadOnlyList<(RoslynLoop Loop, LoopField Field)> Select(CilMethodBody body, IReadOnlyList<(RoslynLoop Loop, LoopField Field)> fields)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.Count == 0 || _moved.Find(_writer.Write(body, fields)) is not { } found) return [];
        var loops = found.Loops
            .SelectMany(static loop => loop.Loads)
            .Select(load => load.Local - body.Locals.Length)
            .Where(static added => added >= 0)
            .Select(added => fields[added].Loop)
            .ToHashSet();
        return [.. fields.Where(field => loops.Contains(field.Loop))];
    }
}
