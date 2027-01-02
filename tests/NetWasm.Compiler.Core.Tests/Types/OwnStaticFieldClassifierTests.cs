// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

// A class constructor initializes the statics of its own type, in the instantiation it runs for.
public sealed class OwnStaticFieldClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("OwnStatics");
    private static readonly EntityKey Type = new(Assembly, 0x02000001);
    private static readonly EntityKey AnotherType = new(Assembly, 0x02000002);
    private static readonly CliTypeIdentity Plain = CliTypeIdentity.Named(Assembly, "", "Owner", false);
    private static readonly CliTypeIdentity Generic = CliTypeIdentity.Named(Assembly, "", "Owner`2", false);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, false);
    private static readonly CliTypeIdentity First = CliTypeIdentity.GenericParameter(method: false, 0);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.GenericParameter(method: false, 1);
    private static readonly CilInstruction Access = new(0, 1, CilOperation.StoreStaticField, new CilOperand.None());
    private static readonly MethodDefinitionModel Constructor =
        new(new(Assembly, 0x06000001), Type, ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 1);

    [Fact]
    public void AConstructedBodyOwnsTheStaticsOfItsInstantiation()
    {
        Assert.True(Classify(Of(Int, Text), new(Type, Of(Int, Text))));
        Assert.False(Classify(Of(Int, Text), new(Type, Of(Text, Int))));
        Assert.False(Classify(Of(Int, Text), new(AnotherType, Of(Int, Text))));
    }

    [Fact]
    public void ATypeThatIsNotGenericOwnsItsStatics()
    {
        Assert.True(Classify(Plain, new(Type, Plain)));
        Assert.True(Classify(Plain, new(Type, null)));
        Assert.False(Classify(Plain, new(AnotherType, Plain)));
    }

    // The definition's body names its own type by the type's parameters, each in its place.
    [Fact]
    public void ADefinitionsBodyOwnsTheStaticsOfItsOwnParameters()
    {
        Assert.True(Classify(null, new(Type, Of(First, Second))));
        Assert.True(Classify(null, new(Type, Plain)));
        Assert.True(Classify(null, new(Type, null)));
        Assert.False(Classify(null, new(Type, Of(Second, First))));
        Assert.False(Classify(null, new(Type, Of(First, Int))));
        Assert.False(Classify(null, new(Type, Of(First, CliTypeIdentity.GenericParameter(method: true, 1)))));
        Assert.False(Classify(null, new(AnotherType, Of(First, Second))));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Equal("owners", Assert.Throws<ArgumentNullException>(() => new OwnStaticFieldClassifier(null!)).ParamName);
        var classifier = new OwnStaticFieldClassifier(new Owners(new(Type, null)));
        Assert.Equal("constructor", Assert.Throws<ArgumentNullException>(() => classifier.Classify(null!, null, Access)).ParamName);
        Assert.Equal("access", Assert.Throws<ArgumentNullException>(() => classifier.Classify(Constructor, null, null!)).ParamName);
    }

    private static bool Classify(CliTypeIdentity? instantiation, StaticFieldOwner owner) =>
        new OwnStaticFieldClassifier(new Owners(owner)).Classify(Constructor, instantiation, Access);

    private static CliTypeIdentity Of(CliTypeIdentity first, CliTypeIdentity second) => CliTypeIdentity.GenericInstantiation(Generic, [first, second]);

    private sealed class Owners(StaticFieldOwner owner) : IStaticFieldOwnerReader
    {
        public StaticFieldOwner Read(CilInstruction access) => owner;
    }
}
