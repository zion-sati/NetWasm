// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// Transfers between the parts that start at 0, 4 and 8.
public sealed class PartTransferClassifierTests
{
    [Theory]
    [InlineData(0, 3, false)]
    [InlineData(5, 7, false)]
    [InlineData(9, 30, false)]
    [InlineData(3, 4, false)]
    [InlineData(4, 8, false)]
    [InlineData(3, 5, true)]
    [InlineData(3, 8, true)]
    [InlineData(4, 3, true)]
    [InlineData(8, 4, true)]
    public void OnlyTheStepToTheNextPartsEntryDoesNotCross(int from, int to, bool crosses) =>
        Assert.Equal(crosses, new PartTransferClassifier().Crosses([0, 4, 8], from, to));
}
