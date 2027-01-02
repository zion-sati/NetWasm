// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

public sealed class RemovedDefinitionTests
{
    private const string Whole = """
        public enum Kind { One, Two }
        public class Plain { public static int Old; public static int Later() => 4; public static int Kept() => 1; }
        public class Lost { public static int Own() => 2; }
        """, Less = """
        public enum Kind { One }
        public class Plain { public static int Kept() => 1; }
        """;

    // An edit says what it removes once, by the names it had, which the new metadata doesn't have any more.
    [Fact]
    public void AnEditSaysWhatItRemovesOnce()
    {
        using var edited = new EditedAssembly(Whole);

        var removed = edited.Edit(Less);
        Assert.Equal(AssemblyInputChange.BodiesChanged, removed.Change);
        Assert.Equal(["Kind.Two", "Lost", "Lost..ctor", "Lost.Own", "Plain.Later", "Plain.Old"], removed.Removed.Select(static one => one.ToString()).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(removed.Removed, static one => one.IsVirtual);
        Assert.Empty(removed.Returned);

        var next = edited.Edit(Less.Replace("=> 1", "=> 2", StringComparison.Ordinal));
        Assert.Empty(next.Removed);
    }

    // It has the token it had, so it isn't among those the edit adds.
    [Fact]
    public void WhatComesBackIsNotAdded()
    {
        using var edited = new EditedAssembly(Whole);
        int[] tokens = [edited.Token("Two"), edited.Token("Old"), edited.Token("Later")];
        edited.Edit(Less);

        var returned = edited.Edit(Whole.Replace("public class Lost { public static int Own() => 2; }", "public class New;", StringComparison.Ordinal));
        Assert.Equal(tokens.Order(), returned.Returned);
        Assert.NotEmpty(returned.Added);
        Assert.Empty(returned.Added.Intersect(tokens));
        Assert.Empty(returned.Removed);

        Assert.Empty(edited.Edit(Whole.Replace("public class Lost { public static int Own() => 2; }", "public class New { }", StringComparison.Ordinal)
            .Replace("=> 1", "=> 3", StringComparison.Ordinal)).Returned);
    }

    // The class's objects had it, and the edit that took both away said nothing of what a class without it does.
    [Fact]
    public void WhatWentWithItsClassIsRemovedAgainWhenTheClassComesBackWithoutIt()
    {
        using var edited = new EditedAssembly(Whole);
        edited.Edit(Less);

        var back = edited.Edit(Whole.Replace("public static int Own() => 2;", "", StringComparison.Ordinal));

        Assert.Equal(["Lost.Own"], back.Removed.Select(static one => one.ToString()));
    }

    [Fact]
    public void ReadingThemNeedsEveryActor()
    {
        var (owners, definitions) = (ImageDefinitionReaderFactory.CreateOwners(), ImageDefinitionReaderFactory.Create());

        Assert.Throws<ArgumentNullException>("owners", () => new KeptDefinitionReader(null!, definitions, null!, null!));
        Assert.Throws<ArgumentNullException>("definitions", () => new KeptDefinitionReader(owners, null!, null!, null!));
        Assert.Throws<ArgumentNullException>("names", () => new KeptDefinitionReader(owners, definitions, null!, null!));
        Assert.Throws<ArgumentNullException>("objectFields", () => new KeptDefinitionReader(owners, definitions, new DefinitionNameReader(), null!));
    }

    [Theory]
    [InlineData("Run")]
    [InlineData("<Run>b__0_1")]
    public void OnlyANameThatTheCompilerMadeUpIsGenerated(string name) =>
        Assert.Equal(name[0] == '<' ? name : null, new KeptDefinition(0x06000001, name, default).GeneratedName);
}
