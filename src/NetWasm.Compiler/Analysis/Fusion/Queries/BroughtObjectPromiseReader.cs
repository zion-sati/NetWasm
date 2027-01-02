// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// A query gains when the objects its calls brought are gone (BroughtObjectGainReader). One whose calls brought none cannot,
// nor can one with an object that plainly stays: a fusion goes through the whole method, and most calls that make an
// object make one to keep.
internal sealed class BroughtObjectPromiseReader(IMadeObjectReader made, IMethodRewriteRule arranging, IStayingObjectReader staying) : IQueryPromiseReader
{
    private readonly IMadeObjectReader _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly IMethodRewriteRule _arranging = arranging ?? throw new ArgumentNullException(nameof(arranging));
    private readonly IStayingObjectReader _staying = staying ?? throw new ArgumentNullException(nameof(staying));

    public ImmutableArray<bool> Read(CilMethodBody body, CilMethodBody opened, ImmutableArray<ImmutableHashSet<int>> owners)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(opened);
        var arranged = _arranging.Rewrite(opened);
        var (made, brought) = (_made.Read(body), _made.Read(arranged));
        int[] constructions = [.. brought.Select(static made => made.Index).Where(index => arranged.Instructions[index].Operation == CilOperation.NewObject)];
        var staying = constructions.Except(_staying.Read(arranged, constructions)).ToHashSet();
        return [.. owners.Select(Promises)];

        bool Promises(ImmutableHashSet<int> lines)
        {
            var had = made.Where(made => lines.Contains(made.Line)).CountBy(static made => made.Class, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
            var classes = brought.Where(made => lines.Contains(made.Line)).ToLookup(static made => made.Class, StringComparer.Ordinal)
                .Where(kind => kind.Count() > had.GetValueOrDefault(kind.Key)).ToArray();
            return classes.Length > 0 && classes.All(kind => kind.Count(made => staying.Contains(made.Index)) <= had.GetValueOrDefault(kind.Key));
        }
    }
}
