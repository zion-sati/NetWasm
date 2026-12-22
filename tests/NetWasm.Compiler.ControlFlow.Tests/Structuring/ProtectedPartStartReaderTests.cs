// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// The parts a group's nested groups divide its protected code into.
public sealed class ProtectedPartStartReaderTests
{
    private readonly ProtectedPartStartReader _reader = new();

    [Fact]
    public void APartStartsWithTheTryAndWithEachNestedGroup()
    {
        Assert.Equal([1], _reader.Read(new(new(1, 10, []), [])));
        Assert.Equal([1, 1, 6], _reader.Read(new(new(1, 10, []), [new(1, 2, []), new(6, 2, [])])));
    }

    [Fact]
    public void NestedGroupsOutOfTryOrderAreRejected() =>
        Assert.Throws<InvalidOperationException>(() => _reader.Read(new(new(0, 10, []), [new(6, 2, []), new(2, 2, [])])));
}
