// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays.LoopVersions;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

public sealed class LoopChangesTests
{
    // The index is local 0, local 1 is stored and local 2 has its address taken.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void LeavesAloneOnlyALocalNothingChanges(int local, bool alone) => Assert.Equal(
        alone,
        new LoopChanges(0, new Dictionary<int, int> { [1] = 1 }, new HashSet<int> { 2 }).LeavesAlone(local));
}
