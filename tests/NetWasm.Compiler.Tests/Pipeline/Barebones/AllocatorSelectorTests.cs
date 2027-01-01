// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class AllocatorSelectorTests
{
    private const string Default = "NetWasm.Allocator=default.a";

    // Each archive's file name says which functions it defines.
    [Theory]
    [InlineData("", $"sample=add.a {Default}", $"sample=add.a {Default}")]
    [InlineData("run", Default, Default)]
    // The program's own.
    [InlineData("run malloc free", $"sample=add.a {Default}", "sample=add.a")]
    // A library's, under its own name too.
    [InlineData("run", $"sample=add.a fast=malloc+free+calloc.a {Default}",
        "sample=add.a fast=malloc+free+calloc.a NetWasm.Allocator=malloc+free+calloc.a")]
    // One archive under two names, and an allocator of two archives.
    [InlineData("", $"one=malloc+free.a two=malloc+free.a {Default}",
        "one=malloc+free.a two=malloc+free.a NetWasm.Allocator=malloc+free.a")]
    [InlineData("", $"one=malloc.a two=free.a {Default}", "one=malloc.a two=free.a NetWasm.Allocator=malloc.a NetWasm.Allocator=free.a")]
    public void OneAllocatorServesTheProgramAndItsLibraries(string program, string archives, string selected) =>
        Assert.Equal(Archives(selected), Selector().Select(Archives(archives), Names(program)));

    [Theory]
    [InlineData("malloc free", "fast=malloc+free.a", "the program and its native library 'malloc+free.a' both define")]
    [InlineData("free", "fast=malloc.a", "the program and its native library 'malloc.a' both define")]
    [InlineData("malloc", "", "define 'malloc' alone")]
    [InlineData("", "fast=add+free.a", "define 'free' alone")]
    public void AnAllocatorIsBothFunctionsFromOnePlace(string program, string archives, string problem)
    {
        var failure = Assert.Throws<CompilerException>(() => Selector().Select(Archives(archives), Names(program)));

        Assert.Equal(DiagnosticCode.NativeInterop, failure.Diagnostic.Code);
        Assert.Contains(problem, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("functions", () => new AllocatorSelector(null!));
        Assert.Throws<ArgumentNullException>("programFunctions", () => Selector().Select([], null!));
    }

    private static AllocatorSelector Selector() => new(EmissionFixtures.Fake<INativeArchiveFunctionTypeReader>((_, arguments) =>
        Path.GetFileNameWithoutExtension((string)arguments[0]!).Split('+')
            .ToImmutableDictionary(static name => name, static _ => new NativeFunctionType([], CliValueKind.Void))));

    private static ImmutableHashSet<string> Names(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries)];

    private static ImmutableArray<(string Library, string Path)> Archives(string text) =>
        [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static item => item.Split('=')).Select(static item => (item[0], item[1]))];
}
