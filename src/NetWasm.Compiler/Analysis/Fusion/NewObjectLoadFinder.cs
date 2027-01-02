// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Of the objects the body makes.
internal sealed class NewObjectLoadFinder(ILocalUseReader uses, IReplaceableConstructionReader constructions) : IObjectLoadFinder
{
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public IEnumerable<ObjectLoad> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _uses.Read(body)
            .Where(pair => body.Locals[pair.Key] == CliValueKind.ManagedReference && pair.Value.Addresses.IsEmpty &&
                pair.Value.Stores.Any(store => _constructions.Read(body.Instructions[store - 1]) is not null))
            .SelectMany(static pair => pair.Value.Loads.Select(load => new ObjectLoad(load, pair.Value.Stores)));
    }
}
