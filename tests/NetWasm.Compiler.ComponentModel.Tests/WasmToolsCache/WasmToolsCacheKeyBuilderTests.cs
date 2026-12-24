// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel.Tests.WasmToolsCache;

public sealed class WasmToolsCacheKeyBuilderTests : CacheDirectoryTests
{
    private static readonly ExternalToolCommand Command = new("node", ["run-wasm-tools.mjs", "wasm-tools.wasm"]);

    private WasmToolsCacheKeyBuilder Create(ExternalToolCommand? command = null) => new(command ?? Command, CacheDirectory);

    private WasmToolsCacheKey? Build(params string[] arguments) => Create().Build([.. arguments]);

    [Fact]
    public void ACommandThatIsNotPureHasNoKey() => Assert.Null(Build("validate", Input("module.wasm", "m")));

    [Theory]
    [InlineData("component", "wit")]
    [InlineData("component", "embed")]
    [InlineData("parse")]
    public void AnArgumentLessCommandHasNoKey(params string[] arguments) => Assert.Null(Build(arguments));

    [Theory]
    [InlineData("component", "wit")]
    [InlineData("component", "embed")]
    [InlineData("parse")]
    public void EachPureCommandWithAnInputHasAKey(params string[] command)
    {
        var key = Build([.. command, Input("input.wit.wasm", "wit")]);

        Assert.NotNull(key);
        Assert.Null(key.OutputPath);
    }

    [Fact]
    public void ACommandIsKeptInAFileNamedByItsKeyUnderADirectoryOfItsFirstTwoCharacters()
    {
        var key = Build("component", "wit", Input("input.wit.wasm", "wit"))!;

        Assert.Equal(64, key.Key.Length);
        Assert.Matches("^[0-9a-f]+$", key.Key);
        Assert.Equal(Path.Combine(CacheDirectory, key.Key[..2], key.Key), key.EntryPath);
    }

    [Theory]
    [InlineData("-o")]
    [InlineData("--output")]
    public void TheArgumentAfterAnOutputFlagIsTheFileTheCommandWritesAndIsNotInTheKey(string flag)
    {
        var source = Input("environment.wat", "(module)");

        var first = Build("parse", source, flag, Path.Combine(Root, "a.wasm"))!;
        var second = Build("parse", source, flag, Path.Combine(Root, "b.wasm"))!;

        Assert.Equal(Path.Combine(Root, "a.wasm"), first.OutputPath);
        Assert.Equal(Path.Combine(Root, "b.wasm"), second.OutputPath);
        Assert.Equal(first.Key, second.Key);
    }

    [Fact]
    public void AnOutputFlagWithNothingAfterItIsAnArgumentLikeAnyOther()
    {
        var source = Input("environment.wat", "(module)");

        var key = Build("parse", source, "-o")!;

        Assert.Null(key.OutputPath);
        Assert.NotEqual(Build("parse", source)!.Key, key.Key);
    }

    [Fact]
    public void ACommandThatNamesADirectoryHasNoKey() => Assert.Null(Build("component", "wit", Root, "--json"));

    [Fact]
    public void AnInputFilesContentIsInTheKey()
    {
        var wit = Input("package.wit.wasm", "wit");
        var before = Build("component", "wit", wit)!.Key;

        File.WriteAllText(wit, "changed");

        Assert.NotEqual(before, Build("component", "wit", wit)!.Key);
    }

    [Fact]
    public void AnInputFilesNameIsInTheKeyButNotItsDirectory()
    {
        var first = Build("component", "wit", Input("one/package.wit.wasm", "wit"))!.Key;
        var sameName = Build("component", "wit", Input("two/package.wit.wasm", "wit"))!.Key;
        var otherName = Build("component", "wit", Input("two/other.wit.wasm", "wit"))!.Key;

        Assert.Equal(first, sameName);
        Assert.NotEqual(first, otherName);
    }

    [Fact]
    public void AnArgumentThatIsNoFileIsInTheKeyAsItIs()
    {
        var wit = Input("package.wit.wasm", "wit");

        Assert.NotEqual(Build("component", "embed", wit, "--world", "a")!.Key, Build("component", "embed", wit, "--world", "b")!.Key);
        Assert.Equal(Build("component", "embed", wit, "--world", "a")!.Key, Build("component", "embed", wit, "--world", "a")!.Key);
    }

    [Fact]
    public void TheExecutableIsInTheKey()
    {
        var wit = Input("package.wit.wasm", "wit");

        var node = Create(Command).Build(["component", "wit", wit])!.Key;
        var other = Create(new ExternalToolCommand("bun", Command.ArgumentPrefix)).Build(["component", "wit", wit])!.Key;

        Assert.NotEqual(node, other);
    }

    [Fact]
    public void TheToolsOwnFilesAreKeyedBySizeAndWriteTime()
    {
        var script = Input("run-wasm-tools.mjs", "one");
        var command = new ExternalToolCommand("node", [script]);
        var wit = Input("package.wit.wasm", "wit");
        var original = Create(command).Build(["component", "wit", wit])!.Key;

        File.WriteAllText(script, "two, longer");
        var longer = Create(command).Build(["component", "wit", wit])!.Key;
        File.WriteAllText(script, "two, longer");
        File.SetLastWriteTimeUtc(script, new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var later = Create(command).Build(["component", "wit", wit])!.Key;

        Assert.Equal(3, new[] { original, longer, later }.Distinct().Count());
    }

    [Fact]
    public void AToolFileThatDoesNotExistIsStampedEmpty()
    {
        var wit = Input("package.wit.wasm", "wit");
        var command = new ExternalToolCommand("node", ["not-there.mjs"]);

        Assert.Equal(Create(command).Build(["component", "wit", wit])!.Key, Create(command).Build(["component", "wit", wit])!.Key);
    }

    [Fact]
    public void RejectsAMissingCommandAndABlankDirectory()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmToolsCacheKeyBuilder(null!, CacheDirectory));
        Assert.Throws<ArgumentException>(() => new WasmToolsCacheKeyBuilder(Command, " "));
    }
}
