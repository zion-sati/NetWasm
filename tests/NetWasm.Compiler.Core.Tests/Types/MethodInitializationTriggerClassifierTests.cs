// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

public sealed class MethodInitializationTriggerClassifierTests
{
    private static readonly EntityKey Type = new(new AssemblyIdentity("Initialization"), 0x02000001);
    private static readonly MethodDefinitionModel Method = new(
        new EntityKey(Type.Assembly, 0x06000001), Type, "Read", false,
        MethodSignatureModel.Create(CliValueKind.Void), 1);

    private static readonly MethodDefinitionModel Cctor = Method with
    {
        Key = new EntityKey(Type.Assembly, 0x06000002),
        IsStatic = true,
        Name = ".cctor",
    };

    [Theory]
    [InlineData(true, false, false, "Read", true)]
    [InlineData(false, false, false, ".ctor", true)]
    [InlineData(false, true, false, ".ctor", true)]
    [InlineData(false, true, false, "Read", true)]
    [InlineData(false, false, false, "Read", false)]
    [InlineData(true, false, true, "Read", false)]
    [InlineData(false, false, true, ".ctor", false)]
    [InlineData(false, true, true, "Read", false)]
    [InlineData(true, true, false, ".cctor", false)]
    public void ClassifiesOnlyRequiredMethodTriggers(
        bool isStatic, bool isValueType, bool beforeFieldInit, string name, bool expected)
    {
        var types = new Types(new(Type, "", "Owner", isValueType, [], [Method.Key, Cctor.Key])
        {
            IsBeforeFieldInit = beforeFieldInit,
        });
        var classifier = Assert.IsAssignableFrom<IMethodInitializationTriggerClassifier>(
            new MethodInitializationTriggerClassifier(types, new PreciseStaticConstructorClassifier(new Methods())));

        Assert.Equal(expected, classifier.Classify(Method with { IsStatic = isStatic, Name = name }));
        Assert.Equal(name == ".cctor" ? 0 : 1, types.Reads);
    }

    // A strict type triggers its initialization only where it declares an initializer to run: a static method, a
    // constructor or a value type's instance method of a type that is not beforefieldinit but declares no .cctor, as
    // Roslyn's <PrivateImplementationDetails>, triggers nothing.
    [Theory]
    [InlineData(true, "Read", false)]
    [InlineData(false, ".ctor", false)]
    [InlineData(false, "Read", true)]
    public void ATypeWithoutAnInitializerTriggersNothing(bool isStatic, string name, bool isValueType)
    {
        var types = new Types(new(Type, "", "Owner", isValueType, [], [Method.Key]));

        var classifier = new MethodInitializationTriggerClassifier(types,
            new PreciseStaticConstructorClassifier(new Methods()));

        Assert.False(classifier.Classify(Method with { IsStatic = isStatic, Name = name }));
    }

    // The precise answer is the one Compiler.Core gives everywhere; this classifier adds only which invocations ask.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AsksTheStaticConstructorClassifierAboutTheOwner(bool precise)
    {
        var owner = new TypeDefinitionModel(Type, "", "Owner", false, [], []);
        var constructors = new Constructors(precise);

        Assert.Equal(precise, new MethodInitializationTriggerClassifier(new Types(owner), constructors)
            .Classify(Method with { IsStatic = true }));
        Assert.Same(owner, Assert.Single(constructors.Asked));
        // An instance method of a reference type triggers nothing whatever the type declares, so it doesn't ask.
        new MethodInitializationTriggerClassifier(new Types(owner), constructors).Classify(Method);
        Assert.Single(constructors.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var types = new Types(new(Type, "", "Owner", false, [], []));
        var constructors = new PreciseStaticConstructorClassifier(new Methods());
        Assert.Throws<ArgumentNullException>(() => new MethodInitializationTriggerClassifier(null!, constructors));
        Assert.Throws<ArgumentNullException>(() => new MethodInitializationTriggerClassifier(types, null!));
        var classifier = Assert.IsAssignableFrom<IMethodInitializationTriggerClassifier>(
            new MethodInitializationTriggerClassifier(types, constructors));
        Assert.Throws<ArgumentNullException>(() => classifier.Classify(null!));
        Assert.Equal(0, types.Reads);
    }

    private sealed class Constructors(bool precise) : IPreciseStaticConstructorClassifier
    {
        public List<TypeDefinitionModel> Asked { get; } = [];

        public bool Classify(TypeDefinitionModel type)
        {
            Asked.Add(type);
            return precise;
        }
    }

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == Cctor.Key ? Cctor : Method;
    }

    private sealed class Types(TypeDefinitionModel definition) : ITypeRepository
    {
        public int Reads { get; private set; }
        public TypeDefinitionModel GetTypeDefinition(EntityKey key)
        {
            Assert.Equal(Type, key);
            Reads++;
            return definition;
        }
    }
}
