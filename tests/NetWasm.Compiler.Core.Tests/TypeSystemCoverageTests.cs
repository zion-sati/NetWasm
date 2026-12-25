// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class TypeSystemCoverageTests
{
    private static readonly AssemblyIdentity Assembly = new("TypeSystemTests");

    [Theory]
    [InlineData("u2", CliValueKind.I4)]
    [InlineData("u8", CliValueKind.I8)]
    public void GenericEnumInstantiationPreservesUnderlyingStorage(string primitive, CliValueKind kind)
    {
        var storage = CliTypeIdentity.Primitive(primitive, kind);
        var definition = CliTypeIdentity.Named(Assembly, "Example", "Outer`1+Code", true)
            .WithStackStorageType(storage);
        var argument = CliTypeIdentity.FromStackKind(CliValueKind.I4);

        var closed = CliTypeIdentity.GenericInstantiation(definition, [argument]);

        Assert.Same(storage, closed.StackStorageType);
        Assert.Equal(kind, closed.StackKind);
        Assert.True(closed.IsValueType);
        Assert.Same(argument, Assert.Single(closed.TypeArguments));
        Assert.Same(storage, closed.Substitute([]).StackStorageType);
    }

    [Fact]
    public void SubstitutionPreservesManagedReferencesAndUnmanagedPointers()
    {
        var parameter = CliTypeIdentity.GenericParameter(method: false, index: 0);
        var argument = CliTypeIdentity.Named(
            Assembly,
            "Example",
            "Node",
            isValueType: false);

        var managedReference = CliTypeIdentity.ManagedByReference(parameter)
            .Substitute([argument]);
        var unmanagedPointer = CliTypeIdentity.UnmanagedPointer(parameter)
            .Substitute([argument]);

        Assert.Equal($"{argument.CanonicalName}&", managedReference.CanonicalName);
        Assert.Equal(CliTypeShape.ManagedByReference, managedReference.Shape);
        Assert.Same(argument, managedReference.ElementType);
        Assert.Equal($"{argument.CanonicalName}*", unmanagedPointer.CanonicalName);
        Assert.Equal(CliTypeShape.UnmanagedPointer, unmanagedPointer.Shape);
        Assert.Same(argument, unmanagedPointer.ElementType);
    }

    // A type definition's derived full name takes no part in its equality or hash, whether or not it was read.
    [Fact]
    public void ADerivedFullNameLeavesEqualityAndHashAlone()
    {
        var key = new EntityKey(Assembly, 0x02000001);
        var read = new TypeDefinitionModel(key, "Example", "Gauge", false, [], []);
        var unread = new TypeDefinitionModel(key, "Example", "Gauge", false, [], []);

        Assert.Equal("Example.Gauge", read.FullName);
        Assert.Equal(read, unread);
        Assert.Equal(read.GetHashCode(), unread.GetHashCode());
    }

    // An identity no numbering has numbered has no number, even for numbering 0, the tag an unwritten slot holds.
    [Fact]
    public void AnUnnumberedIdentityHasNoNumber()
    {
        var type = CliTypeIdentity.Named(Assembly, "Example", "Numbered", false);

        Assert.False(type.TryGetNumber(0, out _));
        Assert.False(type.TryGetNumber(1, out _));
        type.SetNumber(1, 7);
        Assert.True(type.TryGetNumber(1, out var number));
        Assert.Equal(7, number);
        Assert.False(type.TryGetNumber(2, out _));
    }

    // Two methods are equivalent descriptors only when every method they link to is the same, or both link to none.
    [Theory]
    [InlineData(nameof(MethodDefinitionModel.NativeImportForwarder))]
    [InlineData(nameof(MethodDefinitionModel.ForwardsNativeImport))]
    [InlineData(nameof(MethodDefinitionModel.NativeDelegateStub))]
    [InlineData(nameof(MethodDefinitionModel.NativeDelegateCallback))]
    [InlineData(nameof(MethodDefinitionModel.NativeDelegateCallbackOf))]
    [InlineData(nameof(MethodDefinitionModel.RuntimeAsyncResumer))]
    [InlineData(nameof(MethodDefinitionModel.RuntimeAsyncBody))]
    [InlineData(nameof(MethodDefinitionModel.RuntimeAsyncBodyOf))]
    [InlineData(nameof(MethodDefinitionModel.LoopTwinOf))]
    public void DescriptorEquivalenceComparesEachLinkedMethod(string link)
    {
        var declaring = CliTypeIdentity.Named(Assembly, "Example", "Methods", false);
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 0);
        EntityKey linked = new(Assembly, 0x06000002), other = new(Assembly, 0x06000003);
        MethodInstanceModel Linking(EntityKey? key) => new(link switch
        {
            nameof(MethodDefinitionModel.NativeImportForwarder) => definition with { NativeImportForwarder = key },
            nameof(MethodDefinitionModel.ForwardsNativeImport) => definition with { ForwardsNativeImport = key },
            nameof(MethodDefinitionModel.NativeDelegateStub) => definition with { NativeDelegateStub = key },
            nameof(MethodDefinitionModel.NativeDelegateCallback) => definition with { NativeDelegateCallback = key },
            nameof(MethodDefinitionModel.NativeDelegateCallbackOf) => definition with { NativeDelegateCallbackOf = key },
            nameof(MethodDefinitionModel.RuntimeAsyncResumer) => definition with { RuntimeAsyncResumer = key },
            nameof(MethodDefinitionModel.RuntimeAsyncBody) => definition with { RuntimeAsyncBody = key },
            nameof(MethodDefinitionModel.RuntimeAsyncBodyOf) => definition with { RuntimeAsyncBodyOf = key },
            _ => definition with { LoopTwinOf = key },
        }, declaring, [], signature);

        Assert.True(Linking(linked).HasEquivalentDescriptorFacts(Linking(linked)));
        Assert.True(Linking(null).HasEquivalentDescriptorFacts(Linking(null)));
        Assert.False(Linking(linked).HasEquivalentDescriptorFacts(Linking(other)));
        Assert.False(Linking(linked).HasEquivalentDescriptorFacts(Linking(null)));
        Assert.False(Linking(null).HasEquivalentDescriptorFacts(Linking(linked)));
    }

    // An unbound JavaScript import compiles to the same throw whatever it imports, so descriptors differ only in
    // whether a method is one; being one gives it a managed body.
    [Fact]
    public void UnboundJavaScriptImportsAreEquivalentByPresence()
    {
        var declaring = CliTypeIdentity.Named(Assembly, "Example", "Methods", false);
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 0);
        MethodInstanceModel Importing(InteropImportDeclaration? import) =>
            new(definition with { UnboundJSImport = import }, declaring, [], signature);
        var answer = Importing(new("answer", "Lib.m"));

        Assert.True(answer.HasEquivalentDescriptorFacts(Importing(new("other", "Other.m"))));
        Assert.False(answer.HasEquivalentDescriptorFacts(Importing(null)));
        Assert.False(Importing(null).HasEquivalentDescriptorFacts(answer));
        Assert.True(answer.Definition.HasManagedBody);
        Assert.False(Importing(null).Definition.HasManagedBody);
    }
}
