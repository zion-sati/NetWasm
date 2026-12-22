// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ArgumentUses;

public sealed class FieldAddressReadDeciderTests
{
    private readonly FieldAddressReadDecider _decider = new();

    [Theory]
    [InlineData("LoadField", true)]
    [InlineData("StoreField", false)]
    [InlineData("LoadFieldAddress", false)]
    public void OnlyAFieldLoadRightAfterReadsTheFieldAlone(string next, bool reads) => Assert.Equal(reads,
        _decider.ReadsFieldOnly(
            Body([Point], [I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, Enum.Parse<CilOperation>(next)), I(2, CilOperation.Return)]), 0));

    [Fact]
    public void ItNeedsABody() => Assert.Throws<ArgumentNullException>(() => _decider.ReadsFieldOnly(null!, 0));
}
