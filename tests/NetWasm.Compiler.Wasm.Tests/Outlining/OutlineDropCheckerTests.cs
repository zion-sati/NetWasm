// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Outlining.Regions;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class OutlineDropCheckerTests
{
    private readonly OutlineDropChecker _checker = new();

    [Fact]
    public void CallsOfFunctionsThatTakeAndReturnNothingCanGo() =>
        _checker.Check(Read(Body(Locals(), Call, Call, Return)), Region(0, 2, drop: 2), static function => function == 1);

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void DropsOutsideTheBodyFail(int drop) => Assert.Contains($"drops {drop} instructions from 0, past the body",
        Failure(Region(0, 1, drop), static _ => true), StringComparison.Ordinal);

    [Fact]
    public void ACallOfAnotherFunctionFails() => Assert.Contains("drops instruction 0, which is no call",
        Failure(Region(0, 1, drop: 1), static _ => false), StringComparison.Ordinal);

    [Fact]
    public void AnInstructionThatIsNoCallFails() => Assert.Contains("drops instruction 1, which is no call",
        Failure(Region(0, 1, drop: 2), static _ => true), StringComparison.Ordinal);

    private string Failure(NetWasm.Compiler.Wasm.Outlining.WasmOutlineRegion region, Func<uint, bool> takesNothing) =>
        Assert.Throws<InvalidOperationException>(() =>
            _checker.Check(Read(Body(Locals(), Call, Return)), region, takesNothing)).Message;
}
