// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class SingleEntryCheckerTests
{
    private readonly SingleEntryChecker _checker = new();

    // The test of the fill loop runs from FillCondition to FillBranch.
    private bool Check(params (int Offset, int Count)[] entries) =>
        _checker.Check(FillLoop(), entries.ToDictionary(entry => entry.Offset, entry => entry.Count), FillCondition, FillBranch);

    [Fact]
    public void FindsATestOnlyTheJumpEnters() => Assert.True(Check((FillCondition, 1), (3, 1)));

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void DeclinesATestSomethingElseEnters(int entries) => Assert.False(Check((FillCondition, entries)));

    [Theory]
    [InlineData(FillCondition + 1)]
    [InlineData(FillBranch)]
    public void DeclinesABranchIntoTheTest(int offset) => Assert.False(Check((FillCondition, 1), (offset, 1)));
}
