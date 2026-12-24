// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ArgumentUses;

public sealed class ArgumentWriteDeciderTests
{
    private readonly ArgumentWriteDecider _decider = new();

    [Theory]
    [InlineData("StoreArgument", 1, true)]
    [InlineData("LoadArgumentAddress", 1, true)]
    [InlineData("StoreArgument", 0, false)]
    [InlineData("LoadArgument", 1, false)]
    [InlineData("StoreLocal", 1, false)]
    public void AStoreOrTheAddressOfTheArgumentWritesIt(string operation, int index, bool written) => Assert.Equal(written,
        _decider.IsWritten(Body([], [I(0, Enum.Parse<CilOperation>(operation), Local(index)), I(1, CilOperation.Return)]), 1));

    [Fact]
    public void ItNeedsABody() => Assert.Throws<ArgumentNullException>(() => _decider.IsWritten(null!, 0));
}
