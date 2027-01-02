// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Tests.Inputs;

// An unchanged assembly's detail is taken from the last compile, but never where that numbered its definitions otherwise.
public sealed class PatchableAssemblyInputsTests
{
    private const string First = "public static class Texts { static int Last(string text) => text.Length + 7; }";
    private const string Added = "public static class Texts { static int Before() => 5; static int Last(string text) => text.Length + 7; }";

    [Fact]
    public void AnUnchangedAssemblyKeepsItsDetail()
    {
        using var program = Edited();
        var last = program.Inputs.Assemblies.Single();

        Assert.Same(last.Detail, Read(program.Current, program.Inputs).Detail);

        // It is what reading it again gives.
        var read = Read(program.Current, new([last with { Content = default }]));
        Assert.NotSame(last.Detail, read.Detail);
        Assert.Equal((last.Detail!.Shape, last.Detail.ModuleShape), (read.Detail!.Shape, read.Detail.ModuleShape));
        Assert.Equal(last.Detail.Bodies.OrderBy(static body => body.Key), read.Detail.Bodies.OrderBy(static body => body.Key));
        Assert.Equal(last.Detail.Definitions.OrderBy(static definition => definition.Value.Token), read.Detail.Definitions.OrderBy(static definition => definition.Value.Token));
    }

    // It has the numbers of its image, and the last one had those of the program that ran.
    [Fact]
    public void ACompileThatStartsAnewReadsItAgain()
    {
        using var program = Edited();
        var last = program.Inputs.Assemblies.Single();
        using var anew = StartAnew(program);

        var read = Read(anew, program.Inputs);

        Assert.Equal(last.Content, read.Content);
        // Before() came later, so it had the last number there and has the first one here.
        Assert.NotEqual(last.Detail!.Bodies.OrderBy(static body => body.Key), read.Detail!.Bodies.OrderBy(static body => body.Key));
    }

    // The program that ran keeps a method that an edit removed. The other numbers are the same.
    [Fact]
    public void ACompileThatStartsAnewHasNoRemovedMethod()
    {
        using var program = new EditedAssembly("public static class Texts { static int Last(string text) => text.Length + 7; static int After() => 5; }");
        program.Edit(First);
        var last = program.Inputs.Assemblies.Single();
        using var anew = StartAnew(program);

        var read = Read(anew, program.Inputs);

        Assert.Equal(last.Content, read.Content);
        Assert.Equal(last.Detail!.Definitions.Count - 1, read.Detail!.Definitions.Count);
        Assert.All(read.Detail.Definitions, definition => Assert.Equal(last.Detail.Definitions[definition.Key], definition.Value));
    }

    private static ManagedAssembly StartAnew(EditedAssembly program) => ManagedAssemblyTestFactory.Parse("memory/fixture.dll",
        program.Current.Image.ToArray(), AssemblyIdentityAliases.Empty, new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create());

    private static EditedAssembly Edited()
    {
        var program = new EditedAssembly(First);
        program.Edit(Added);
        Assert.False(program.Current.Tokens.AreImages);
        return program;
    }

    private static AssemblyInputs Read(ManagedAssembly assembly, CompilationInputs last) => CompilationInputReaderFactory.Create()
        .Read(new([assembly], assembly.Identity, [], [], []), last, ImmutableHashSet.Create("Fixture")).Assemblies.Single();
}
