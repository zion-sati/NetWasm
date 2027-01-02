// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

public sealed class MemberCalleeResolverTests
{
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Maybe = Type("Maybe", valueType: true);

    private readonly ExecutionPlannerFixture _f = new();
    private readonly Creations _creations;

    public MemberCalleeResolverTests() => _creations = new(_f.Method(70, "Ctor", isStatic: true), _f.Method(71, "op_Implicit", isStatic: true));

    private MemberCalleeResolver Resolver() => new(_f, _creations, _creations);

    [Fact]
    public void AMethodRunsItself()
    {
        var method = _f.Method(1, "Run", Text);

        Assert.Same(method, Resolver().Resolve(method));
    }

    [Fact]
    public void AnOrdinaryConstructorRunsItself()
    {
        var constructor = _f.Method(1, ".ctor");

        Assert.Same(constructor, Resolver().Resolve(constructor));
        Assert.Empty(_creations.Asked);
    }

    [Fact]
    public void AStringsConstructorRunsTheMethodThatCreatesTheString()
    {
        var constructor = _f.Method(1, ".ctor", Text);

        Assert.Same(_creations.Text, Resolver().Resolve(constructor));
        Assert.Equal([constructor.Definition], _creations.Asked);
    }

    [Fact]
    public void ANullablesConstructorRunsTheMethodThatCreatesTheNullable()
    {
        _f.NullableTypes[Maybe] = Scalar;

        Assert.Same(_creations.Nullable, Resolver().Resolve(_f.Method(1, ".ctor", Maybe)));
        Assert.Equal([Maybe], _creations.Asked);
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndMembers()
    {
        Assert.Throws<ArgumentNullException>(() => new MemberCalleeResolver(null!, _creations, _creations));
        Assert.Throws<ArgumentNullException>(() => new MemberCalleeResolver(_f, null!, _creations));
        Assert.Throws<ArgumentNullException>(() => new MemberCalleeResolver(_f, _creations, null!));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!));
    }

    private sealed class Creations(MethodInstanceModel text, MethodInstanceModel nullable) :
        IStringCreationMethodResolver, INullableCreationMethodResolver
    {
        public MethodInstanceModel Text => text;

        public MethodInstanceModel Nullable => nullable;

        public List<object> Asked { get; } = [];

        public MethodInstanceModel Resolve(MethodDefinitionModel constructor, int offset)
        {
            Asked.Add(constructor);
            return text;
        }

        public MethodInstanceModel Resolve(CliTypeIdentity type)
        {
            Asked.Add(type);
            return nullable;
        }
    }
}

public sealed class ConcreteDelegateTypeRecognizerTests
{
    private readonly ExecutionPlannerFixture _f = new();

    [Theory]
    [InlineData("System", "Delegate", false)]
    [InlineData("System", "MulticastDelegate", false)]
    [InlineData("Fixture", "Callback", true)]
    public void ADelegateTypeIsConcreteUnlessItIsABaseOfThemAll(string space, string name, bool concrete)
    {
        var type = Type(name);
        _f.Delegates.Add(type);
        _f.Definitions[type] = new TypeDefinitionModel(new EntityKey(Assembly, 60), space, name, false, [], []);

        Assert.Equal(concrete, new ConcreteDelegateTypeRecognizer(_f, _f).Recognize(type));
    }

    [Fact]
    public void AnotherTypeIsNoDelegateType()
    {
        Assert.False(new ConcreteDelegateTypeRecognizer(_f, _f).Recognize(Type("Widget")));
        Assert.Empty(_f.DefinitionLookups);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ConcreteDelegateTypeRecognizer(null!, _f));
        Assert.Throws<ArgumentNullException>(() => new ConcreteDelegateTypeRecognizer(_f, null!));
    }
}
