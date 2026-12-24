// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// A temporary resolver that finds the one producer it is given, recording the loads it was asked about.
internal sealed class FakeTemporaries(int? producer) : ITemporaryResolver
{
    public List<int> Loads { get; } = [];

    public int? Resolve(int load, CopyScan scan, List<int> chain)
    {
        Loads.Add(load);
        return producer;
    }
}
