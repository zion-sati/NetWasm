// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// `builder.Add(x)` inlined into a loop, whose other path calls a method on the builder: the call takes the struct's
// address, so the struct stays in memory, and each iteration reads the span and the count it did not change and waits for
// the count the last one stored. When no one keeps the address, only the calls that take it can change a field behind the
// loop's back, so the loop reads the fields from locals and loads them again after such a call. An inner loop comes before
// the ones around it, which then leave the fields as they are. `list.Add(x)` on a list the method made is the same with an
// object in place of the struct, as long as no one else has it. A body without the operation `source` has no such field.
internal sealed class LoopFieldLocalizer(
    IMethodBranchLayoutReader layouts,
    IRoslynLoopFinder loops,
    ILoopFieldMethodReader methods,
    ILoopFieldFinder fields,
    ILoopFieldSelector selector,
    ILoopFieldWriter writer,
    CilOperation source,
    bool enabled) : ILoopStoreForwarder
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly ILoopFieldMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILoopFieldFinder _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ILoopFieldSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    private readonly ILoopFieldWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !Contains(body, CilOperation.Branch) || !Contains(body, source)) return body;
        var layout = _layouts.Read(body);
        var loops = _loops.Find(layout);
        if (_methods.Read(body, layout, loops) is not { } method) return body;
        var found = new List<(RoslynLoop Loop, LoopField Field)>();
        // The loops come in the order of their jumps, so from the last one back an inner loop comes before its outer one,
        // and the last one that found a field starts first of those that did.
        foreach (var loop in loops.Reverse())
        {
            if (found.Count != 0 && found[^1].Loop.Jump < loop.End) continue;
            found.AddRange(_fields.Find(method, loop).Select(field => (loop, field)));
        }
        var selected = _selector.Select(body, found);
        return selected.Count == 0 ? body : _writer.Write(body, selected);
    }

    private static bool Contains(CilMethodBody body, CilOperation operation) =>
        body.Instructions.Any(instruction => instruction.Operation == operation);
}
