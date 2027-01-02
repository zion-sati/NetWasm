// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Tests.Inputs;

public sealed class ExtensionMarkFinderTests
{
    private const string None = "public static class Texts { public static int Last(string text) => text.Length; }";
    private const string One = "public static class Texts { public static int Last(string text) => text.Length; } public static class More { public static int Twice(this int value) => value * 2; }";
    private const string Own = "namespace System.Runtime.CompilerServices { public sealed class ExtensionAttribute : System.Attribute; }";

    [Theory]
    [InlineData(None, false)]
    [InlineData(One, true)]
    [InlineData("[assembly: System.CLSCompliant(false)] " + One, true)]
    [InlineData("[assembly: System.CLSCompliant(false)] " + None, false)]
    // The C# compiler takes the assembly's own where it has one.
    [InlineData(One + Own, false)]
    [InlineData("[assembly: Extension] " + None + " public sealed class ExtensionAttribute : System.Attribute;", false)]
    public void TheAttributeOfTheBaseLibraryIsTheMark(string source, bool isMarked)
    {
        using var assembly = new EditedAssembly(source);

        Assert.Equal(isMarked, !new ExtensionMarkFinder().Find(assembly.Current.Reader, assembly.Current.Reader.GetAssemblyDefinition().GetCustomAttributes()).IsNil);
        Assert.Equal(isMarked, assembly.Inputs.Assemblies.Single().Detail!.HasExtensions);
    }

    // The C# compiler takes the base library's, so only another compiler refers to one of another library.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneOfAnotherLibraryIsNot(bool isOfBaseLibrary)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("App.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var (library, other) = (Reference("System.Runtime"), Reference("Other"));
        metadata.AddTypeReference(library, metadata.GetOrAddString("System"), metadata.GetOrAddString("Object"));
        var attribute = metadata.AddTypeReference(isOfBaseLibrary ? library : other, metadata.GetOrAddString("System.Runtime.CompilerServices"), metadata.GetOrAddString("ExtensionAttribute"));
        var constructor = metadata.AddMemberReference(attribute, metadata.GetOrAddString(".ctor"), metadata.GetOrAddBlob(new byte[] { 0x20, 0, 1 }));
        metadata.AddCustomAttribute(metadata.AddAssembly(metadata.GetOrAddString("App"), new(1, 0, 0, 0), default, default, default, AssemblyHashAlgorithm.Sha1),
            constructor, metadata.GetOrAddBlob(new byte[] { 1, 0, 0, 0 }));
        var image = new BlobBuilder();
        new MetadataRootBuilder(metadata).Serialize(image, 0, 0);
        using var provider = MetadataReaderProvider.FromMetadataImage([.. image.ToArray()]);

        var reader = provider.GetMetadataReader();
        Assert.Equal(isOfBaseLibrary, !new ExtensionMarkFinder().Find(reader, reader.GetAssemblyDefinition().GetCustomAttributes()).IsNil);

        AssemblyReferenceHandle Reference(string name) => metadata.AddAssemblyReference(metadata.GetOrAddString(name), new(1, 0, 0, 0), default, default, default, default);
    }

    [Theory]
    [InlineData(None, One, AssemblyInputChange.Extended)]
    [InlineData(One, None, AssemblyInputChange.BodiesChanged)]
    public void OneThatComesOrGoesIsToldOfByItself(string from, string to, AssemblyInputChange change)
    {
        using var assembly = new EditedAssembly(from);

        var edit = assembly.Edit(to);

        Assert.Equal((change, true), (edit.Change, edit.IsExtensionMarkMoved));
    }

    [Fact]
    public void OneThatStaysIsNot()
    {
        using var assembly = new EditedAssembly(One);

        Assert.False(assembly.Edit(One.Replace("* 2", "* 3", StringComparison.Ordinal)).IsExtensionMarkMoved);
    }

    // The class is listed as annotated anew, and keeps its shape. Another attribute of it does not.
    [Theory]
    [InlineData("public static int Twice(this int value) => value * 2;", "", true)]
    [InlineData("public static int Twice(this int value) => value * 2;", "[System.Obsolete] ", false)]
    [InlineData("", "[System.Obsolete] ", false)]
    [InlineData("public static int Twice(int value) => value * 2;", "", null)]
    public void OneOfAClassThatStaysIsAnAnnotationOfIt(string added, string attribute, bool? isAnnotated)
    {
        const string Class = "public static class More { public static int One() => 1; ";
        foreach (var (from, to) in new[] { (Class + "}", attribute + Class + added + "}"), (attribute + Class + added + "}", Class + "}") })
        {
            using var assembly = new EditedAssembly(One + from.Replace("More", "Others", StringComparison.Ordinal));

            var edit = assembly.Edit(One + to.Replace("More", "Others", StringComparison.Ordinal));

            Assert.Equal(isAnnotated == false, edit.Change == AssemblyInputChange.ShapeChanged);
            Assert.Equal(isAnnotated == true ? 1 : 0, edit.Reannotated.Length);
        }
    }

    [Theory]
    [InlineData("[assembly: System.CLSCompliant(false)] " + One)]
    [InlineData(One + Own)]
    public void AnyOtherAttributeOfTheAssemblyChangesItsShape(string to)
    {
        using var assembly = new EditedAssembly(to.EndsWith(Own, StringComparison.Ordinal) ? None + Own : None);

        Assert.Equal(AssemblyInputChange.ShapeChanged, assembly.Edit(to).Change);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("reader", () => new ExtensionMarkFinder().Find(null!, default));
        Assert.Throws<ArgumentNullException>("extensions", () => new ModuleShapeFingerprinter(null!));
    }
}
