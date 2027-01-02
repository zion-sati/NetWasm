// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

// Bodies by what they make: "1a 2b" is an object of class a at line 1 and one of class b at line 2.
internal sealed class Made : IMadeObjectReader
{
    private readonly Dictionary<CilMethodBody, ImmutableArray<MadeObject>> _objects = new(ReferenceEqualityComparer.Instance);

    public CilMethodBody By(string objects)
    {
        var count = objects.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        var body = Lined(Enumerable.Range(0, count).Aggregate(new CilBuilder(), static (code, _) => code.Op(CilOperation.NewObject)).Return(), 0);
        _objects.Add(body, [.. objects.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static (made, index) => new MadeObject(index, made[0] - '0', made[1..]))]);
        return body;
    }

    public ImmutableArray<MadeObject> Read(CilMethodBody body) => _objects[body];
}
