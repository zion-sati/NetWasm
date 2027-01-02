// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// Takes the code out of the handlers that do nothing, as an iterator's does once the objects it would dispose are gone. Each
// keeps its place and its end, for EmptyFinallyRemover, and the regions inside it go with its code.
internal sealed class QuietHandlerRemover(IQuietHandlerFinder handlers) : IMethodRewriteRule
{
    private readonly IQuietHandlerFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var quiet = _handlers.Find(body);
        if (quiet.IsEmpty) return body;
        var indices = InstructionSpans.Indices(body);
        var code = body.Instructions.ToArray();
        var emptied = new bool[code.Length];
        // One around another is written after it, so of their ends only its own stays.
        foreach (var region in quiet.OrderBy(static region => region.HandlerLength))
        {
            var last = indices.GetValueOrDefault(region.HandlerOffset + region.HandlerLength, code.Length) - 1;
            for (var index = indices[region.HandlerOffset]; index <= last; index++)
            {
                code[index] = code[index] with { Operation = index == last ? CilOperation.EndFinally : CilOperation.Nop, Operand = new CilOperand.None() };
                emptied[index] = true;
            }
        }
        return body with
        {
            Instructions = [.. code],
            ExceptionRegions = [.. body.ExceptionRegions.Where(region => !emptied[indices[region.TryOffset]])],
        };
    }
}
