// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

// Answers with the locals it is given, and keeps what it was asked for.
internal sealed class HeldLocals(params int[] held) : IHeldLocalFinder
{
    public List<ImmutableArray<int>> Asked { get; } = [];

    public ImmutableHashSet<int> Find(CilMethodBody body, IEnumerable<int> locals)
    {
        Asked.Add([.. locals.Order()]);
        return [.. held];
    }
}
