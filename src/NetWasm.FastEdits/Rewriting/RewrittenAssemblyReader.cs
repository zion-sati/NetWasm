// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Outlines;

namespace NetWasm.FastEdits.Rewriting;

internal sealed class RewrittenAssemblyReader(IAssemblyOutliner outliner) : IRewrittenAssemblyReader
{
    private readonly IAssemblyOutliner _outliner = outliner ?? throw new ArgumentNullException(nameof(outliner));

    public RewrittenAssembly Read(EmittedAssembly source, EmittedAssembly result)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(result);
        var before = _outliner.Outline(source.Assembly, source.Symbols);
        var after = _outliner.Outline(result.Assembly, result.Symbols);
        var rewritten = before.Methods.Where(method => after.Methods.GetValueOrDefault(method.Key)?.Body != method.Value.Body).Select(static method => method.Key);
        var isUnchanged = result.Assembly.AsSpan().SequenceEqual(source.Assembly.AsSpan()) && result.Symbols.AsSpan().SequenceEqual(source.Symbols.AsSpan());
        return new(source, before, result, isUnchanged, rewritten.ToFrozenSet(), after.Tokens);
    }
}
