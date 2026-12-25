// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Core.Tests;

public sealed class ProgramNumbersTests
{
    // A program that starts by itself has spare type IDs where edits may join it; one that takes a running program's place has
    // the room that one has.
    [Theory]
    [InlineData(null, 0, false)]
    [InlineData(null, 8, true)]
    [InlineData(40, 0, true)]
    public void EditsNeedRoomForTypes(int? running, int spare, bool expected) =>
        Assert.Equal(expected, (ProgramNumbers.None with { TypeCapacity = running, SpareTypeIds = spare }).TakesEdits);
}
