// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal sealed class MovableStructLoadFinder(IUnwrittenLoadFinder unwritten, IPassedStructReader structs) : IMovableStructLoadFinder
{
    private readonly IUnwrittenLoadFinder _unwritten = unwritten ?? throw new ArgumentNullException(nameof(unwritten));
    private readonly IPassedStructReader _structs = structs ?? throw new ArgumentNullException(nameof(structs));

    public ImmutableHashSet<int> Find(AddressedBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return [.. _unwritten.Find(body).Where(load => _structs.Read(body.Body, body.Body.Instructions[load]) is not null)];
    }
}
