// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

// Reads a body's effects as the test gives them; what was asked is kept.
internal sealed class FixedBodies(Func<ByRefBodyRequest, ByRefBodyEffects> analyze) : IByRefBodyAnalyzer
{
    public List<ByRefBodyRequest> Requests { get; } = [];

    public ByRefBodyEffects Analyze(ByRefBodyRequest request)
    {
        Requests.Add(request);
        return analyze(request);
    }
}
