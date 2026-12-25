// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

// An edit's new instance field of a class the running program has is beside the class's objects, which have no room for it.
public sealed class AddedInstanceFieldTests
{
    [Fact]
    public void AFieldAddedToAClassIsBesideItsObjectsFromThenOn()
    {
        using var assembly = new EditedAssembly("class Item { int _first; double _last; }");

        var delta = assembly.Edit("class Item { int _first; volatile int _middle; double _last; }");

        Assert.Equal(AssemblyInputChange.Extended, delta.Change);
        Assert.Equal(["_middle"], Beside(assembly));
        Assert.Equal([assembly.Token("::_middle")], delta.Added);

        // The next edit's is beside too, wherever it is written, and the class is as the program has it.
        delta = assembly.Edit("class Item { long _own; double _last; int _first; volatile int _middle; }");

        Assert.Equal(AssemblyInputChange.Extended, delta.Change);
        Assert.Equal(["_middle", "_own"], Beside(assembly));

        // Taken away again, it leaves nothing in the objects that another could be read from.
        delta = assembly.Edit("class Item { double _last; int _first; }");

        Assert.Equal(AssemblyInputChange.BodiesChanged, delta.Change);
        Assert.Equal([], Beside(assembly));
    }

    // Nothing holds an object of a class the edit itself adds.
    [Fact]
    public void AnAddedClassHasItsFieldsInItsObjects()
    {
        using var assembly = new EditedAssembly("class Item { int _first; }");

        assembly.Edit("class Item { int _first; } class Other { int _second; }");
        Assert.Equal([], Beside(assembly));
        assembly.Edit("class Item { int _first; } class Other { int _second; int _third; }");

        Assert.Equal(["_third"], Beside(assembly));
    }

    // A struct is copied whole, native code knows a sequential or explicit class by its layout, and no type argument is a pointer.
    [Theory]
    [InlineData("struct Item { int _first; ", "int _second;")]
    [InlineData("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)] struct Item { int _first; ", "int _second;")]
    [InlineData("unsafe class Item { int _first; ", "int* _second;")]
    [InlineData("unsafe class Item { int _first; ", "delegate*<int, void> _second;")]
    [InlineData("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] class Item { int _first; ", "int _second;")]
    public void AnotherFieldChangesTheShape(string type, string field)
    {
        using var assembly = new EditedAssembly(type + "}");

        Assert.Equal(AssemblyInputChange.ShapeChanged, assembly.Edit($"{type}{field} }}").Change);
        Assert.Equal([], Beside(assembly));
    }

    [Fact]
    public void AStaticFieldIsBesideNoObject()
    {
        using var assembly = new EditedAssembly("class Item { int _first; }");

        assembly.Edit("class Item { int _first; static int s_second; }");

        Assert.Equal([], Beside(assembly));
    }

    [Fact]
    public void OnlyATypeHasObjectFields()
    {
        using var assembly = new EditedAssembly("class Item { int _first; }");
        var shape = new InputFingerprint(1, 2);

        Assert.Equal(shape, new ObjectFieldFingerprinter().Fingerprint(assembly.Current, MetadataTokens.FieldDefinitionHandle(1), shape));
        Assert.NotEqual(shape, new ObjectFieldFingerprinter().Fingerprint(assembly.Current, MetadataTokens.TypeDefinitionHandle(2), shape));
        Assert.Throws<ArgumentNullException>("assembly", () => new ObjectFieldFingerprinter().Fingerprint(null!, MetadataTokens.TypeDefinitionHandle(2), shape));
        Assert.Throws<ArgumentNullException>("reader", () => new BesideObjectFieldClassifier(new ValueTypeBaseChecker()).Classify(null!, default));
    }

    private static string[] Beside(EditedAssembly assembly) =>
        [.. assembly.Current.Fields.Values.Where(field => field.IsBesideObject).Select(field => field.Name).Order(StringComparer.Ordinal)];
}
