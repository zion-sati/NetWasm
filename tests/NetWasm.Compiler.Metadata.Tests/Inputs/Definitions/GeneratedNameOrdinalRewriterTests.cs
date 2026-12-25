// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

public sealed class GeneratedNameOrdinalRewriterTests
{
    private readonly GeneratedNameOrdinalRewriter _rewriter = new();

    [Theory]
    [InlineData("<Run>b__4_0", "<Run>b__{4}_0")]
    [InlineData("<.ctor>b__12_3", "<.ctor>b__{12}_3")]
    [InlineData("<Run>g__Local|5_2", "<Run>g__Local|{5}_2")]
    [InlineData("<Run>g__Local_7|5_2", "<Run>g__Local_7|{5}_2")]
    [InlineData("<Run>d__7", "<Run>d__{7}")]
    [InlineData("<A.IShape.Get_1>d__7", "<A.IShape.Get_1>d__{7}")]
    [InlineData("<Pick>d__9`1", "<Pick>d__{9}`1")]
    [InlineData("<>c__DisplayClass5_0", "<>c__DisplayClass{5}_0")]
    [InlineData("<>c__DisplayClass5_0`2", "<>c__DisplayClass{5}_0`2")]
    [InlineData("<>c__9`1", "<>c__{9}`1")]
    [InlineData("<>9__9_1", "<>9__{9}_1")]
    [InlineData("<>o__3", "<>o__{3}")]
    [InlineData("<Run>O__3_0", "<Run>O__{3}_0")]
    // A lambda's or local function's place in its closure class, and what no method numbers.
    [InlineData("<Run>b__0", "<Run>b__0")]
    [InlineData("<Run>g__Local|1", "<Run>g__Local|1")]
    [InlineData("<<Later>b__0>d", "<<Later>b__0>d")]
    [InlineData("<>c", "<>c")]
    [InlineData("<>1__state", "<>1__state")]
    [InlineData("<>8__1", "<>8__1")]
    [InlineData("<Size>k__BackingField", "<Size>k__BackingField")]
    [InlineData("<>f__AnonymousType0`2", "<>f__AnonymousType0`2")]
    [InlineData("<0>__Log", "<0>__Log")]
    [InlineData("Plain4_0", "Plain4_0")]
    public void OnlyAnOrdinalThatCountsMethodsIsRewritten(string name, string rewritten) =>
        Assert.Equal(rewritten, _rewriter.Rewrite(name, ordinal => $"{{{ordinal}}}"));

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("name", () => _rewriter.Rewrite(null!, static _ => ""));
        Assert.Throws<ArgumentNullException>("method", () => _rewriter.Rewrite("", null!));
    }
}
