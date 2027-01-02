// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class FirstStaticConstructorReaderTests
{
    private const string Source = """
        public class C { public static int Value = 5; public static int Read() => Value; }
        public class D { public static int Other = 6; }
        """;

    // One the last compile had, one of a type that is new itself and one of an assembly that is are not.
    [Fact]
    public void OnlyTheFirstOfATypeTheLastCompileHadIsRead()
    {
        using var program = new LoadedFields(Source);
        var (constructor, other) = (program.StaticConstructor("C"), program.StaticConstructor("D"));
        int[] all = [.. program.Metadata.Methods.Where(static method => method.Key.Assembly.Name == "App").Select(static method => method.Key.MetadataToken)];

        Assert.Equal([constructor.Key], Read(program, [.. all.Except([constructor.Key.MetadataToken])], all).Select(static method => method.Key));
        Assert.Equal([constructor.Key, other.Key], Read(program, [], all).Select(static method => method.Key));
        Assert.Equal([constructor.Key], Read(program, [], all, other.DeclaringType.MetadataToken).Select(static method => method.Key));
        Assert.Empty(Read(program, all, all));
        Assert.Empty(Read(program, [], all, change: AssemblyInputChange.Joined));
        Assert.Empty(Read(program, null, null));
        // An assembly read without its bodies has none to tell.
        Assert.Empty(new FirstStaticConstructorReader(new AddedDefinitionReader()).Read(StageFixtures.Inputs with
        {
            Current = new([new("App", default, null)]),
            Changes = new([new("App", AssemblyInputChange.Extended, [])], 0),
        }, program.Services));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new FirstStaticConstructorReader(new AddedDefinitionReader());

        Assert.Throws<ArgumentNullException>("definitions", () => new FirstStaticConstructorReader(null!));
        Assert.Throws<ArgumentNullException>("inputs", () => reader.Read(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(StageFixtures.Inputs, null!));
    }

    private static MethodDefinitionModel[] Read(LoadedFields program, int[]? before, int[]? now, int? addedType = null,
        AssemblyInputChange change = AssemblyInputChange.Extended) =>
        [.. new FirstStaticConstructorReader(new AddedDefinitionReader()).Read(StageFixtures.Inputs with
        {
            Previous = Inputs(before),
            Current = Inputs(now),
            Changes = new([new("App", change, []) { Added = addedType is { } type ? [type] : [] }], 0),
        }, program.Services)];

    private static CompilationInputs Inputs(int[]? bodies) => bodies is null ? CompilationInputs.Empty : new([new("App", default,
        new(default, bodies.ToFrozenDictionary(static token => token, static token => new InputFingerprint(1, 1))))]);
}
