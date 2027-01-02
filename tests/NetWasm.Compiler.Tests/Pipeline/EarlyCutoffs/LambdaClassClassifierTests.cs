// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class LambdaClassClassifierTests
{
    [Theory]
    [InlineData("<>c", true)]
    [InlineData("<>c__DisplayClass5_0", true)]
    [InlineData("EntryPoint+<>c", true)]
    [InlineData("App.EntryPoint+<>c__0`1", true)]
    [InlineData("App.<>c", true)]
    [InlineData("<Run>d__4", false)]
    [InlineData("App.<>c+Circle", false)]
    [InlineData("Circle", false)]
    public void TellsTheClassesOfLambdas(string name, bool isOne) => Assert.Equal(isOne, new LambdaClassClassifier().IsLambdaClass(name));

    [Fact]
    public void NeedsAName() => Assert.Throws<ArgumentNullException>("name", () => new LambdaClassClassifier().IsLambdaClass(null!));
}
