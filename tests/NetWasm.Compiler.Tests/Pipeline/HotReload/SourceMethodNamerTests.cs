// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class SourceMethodNamerTests
{
    [Theory]
    [InlineData("App.Page", "Show", "App.Page.Show")]
    [InlineData("App.Page+Row", "Show", "App.Page.Row.Show")]
    [InlineData("[App]App.Page/Row", "Show", "App.Page.Row.Show")]
    [InlineData("App.Box`1", "Show", "App.Box.Show")]
    [InlineData("App.Page", ".ctor", "App.Page")]
    [InlineData("App.Page+Row", ".cctor", "App.Page.Row")]
    [InlineData("App.Page", "get_Title", "App.Page.Title")]
    [InlineData("App.Page", "set_Title", "App.Page.Title")]
    [InlineData("App.Page", "add_Shown", "App.Page.Shown")]
    [InlineData("App.Page", "remove_Shown", "App.Page.Shown")]
    // A lambda, one that captures, a local function, and the entry point of a program without a Main of its own.
    [InlineData("App.Page+<>c", "<Show>b__0_0", "App.Page.Show")]
    [InlineData("App.Page/<>c__DisplayClass1_0", "<Show>b__0", "App.Page.Show")]
    [InlineData("App.Page", "<Show>g__Local|2_0", "App.Page.Show")]
    [InlineData("Program", "<Main>$", "Program.Main")]
    // An iterator or async method, one of a generic type, and one in a lambda.
    [InlineData("App.Page/<Items>d__3", "MoveNext", "App.Page.Items")]
    [InlineData("App.Page+<Items>d__3`1", "MoveNext", "App.Page.Items")]
    [InlineData("App.Page+<>c+<<Show>b__0_0>d", "MoveNext", "App.Page.Show")]
    // Code of no one method.
    [InlineData("App.Page+<>c", ".cctor", "App.Page")]
    public void NamesTheMethodTheSourceHas(string type, string method, string expected) =>
        Assert.Equal(expected, new SourceMethodNamer().Name(type, method));

    [Fact]
    public void NeedsATypeAndAMethod()
    {
        Assert.Throws<ArgumentNullException>("type", static () => new SourceMethodNamer().Name(null!, "Show"));
        Assert.Throws<ArgumentNullException>("method", static () => new SourceMethodNamer().Name("App.Page", null!));
    }
}
