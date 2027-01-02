// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

// The constructor's type says whether a newobj makes an object, however the instruction names the constructor.
public sealed class ConstructedObjectClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("Constructed");
    private static readonly EntityKey TypeKey = new(Assembly, 0x02000001);
    private static readonly EntityKey ConstructorKey = new(Assembly, 0x06000001);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void OnlyAClassMakesAnObject(bool isValueType, bool expected)
    {
        var program = new Program(isValueType);
        var classifier = new ConstructedObjectClassifier(program, program);
        var constructor = program.GetMethod(ConstructorKey);
        var instance = new MethodInstanceModel(constructor, CliTypeIdentity.FromDefinition(program.GetTypeDefinition(TypeKey)),
            [], constructor.Signature);

        Assert.Equal(expected, classifier.Classify(New(new CilOperand.Entity(ConstructorKey))));
        Assert.Equal(expected, classifier.Classify(New(new CilOperand.MethodInstance(instance))));
    }

    [Fact]
    public void ANativeIntegerIsNoObject()
    {
        var program = new Program(isValueType: true);
        var constructor = program.GetMethod(ConstructorKey);
        var instance = new MethodInstanceModel(constructor, CliTypeIdentity.FromStackKind(CliValueKind.NativeInt), [],
            constructor.Signature);

        Assert.False(new ConstructedObjectClassifier(program, program).Classify(New(new CilOperand.MethodInstance(instance))));
    }

    [Fact]
    public void RejectsNullDependenciesAndInstruction()
    {
        var program = new Program(isValueType: false);

        Assert.Throws<ArgumentNullException>(() => new ConstructedObjectClassifier(null!, program));
        Assert.Throws<ArgumentNullException>(() => new ConstructedObjectClassifier(program, null!));
        Assert.Throws<ArgumentNullException>(() => new ConstructedObjectClassifier(program, program).Classify(null!));
    }

    private static CilInstruction New(CilOperand constructor) => new(0, 5, CilOperation.NewObject, constructor);

    private sealed class Program(bool isValueType) : ITypeRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Sample", "Made", isValueType, ImmutableArray<EntityKey>.Empty, ImmutableArray<EntityKey>.Empty);

        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, TypeKey, ".ctor", false,
            MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 1);
    }
}
