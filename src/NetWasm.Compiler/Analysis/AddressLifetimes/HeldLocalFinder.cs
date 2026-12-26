// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal sealed class HeldLocalFinder(IStructFieldUseReader uses, IPassedAddressResolver passed) : IHeldLocalFinder
{
    private readonly IStructFieldUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IPassedAddressResolver _passed = passed ?? throw new ArgumentNullException(nameof(passed));

    public ImmutableHashSet<int> Find(CilMethodBody body, IEnumerable<int> locals)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(locals);
        var types = locals.ToDictionary(static local => local, local => body.LocalSignatureTypes[local]);
        if (types.Count == 0) return [];
        return [.. _uses.Read(body, CilOperation.LoadLocalAddress, types)
            .Where(use => _passed.Resolve(use).Kind == StructFieldUseKind.Kept)
            .Select(static use => use.Variable)];
    }
}
