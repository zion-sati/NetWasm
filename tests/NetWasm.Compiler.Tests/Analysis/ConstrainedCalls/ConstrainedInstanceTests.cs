// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class ConstrainedInstanceBuilderTests
{
    [Fact]
    public void ResolvesTheMethodOverTheTypeAndMethodArgumentsItIsGiven()
    {
        var resolver = new RecordingInstanceResolver();
        var method = Method(31, 3, "Implementation");

        var instance = new ConstrainedInstanceBuilder(resolver, new NamedSymbols("Fixtures.Type")).Build(method, [IntType], [LongType]);

        var asked = resolver.Asked!.Value;
        Assert.Equal(method.Key.Assembly, asked.Source);
        Assert.Equal(31, asked.Token);
        Assert.Equal("Implementation", asked.Name);
        Assert.Equal(0, asked.Offset);
        Assert.Equal([IntType], asked.Context!.Value.TypeArguments.ToArray());
        Assert.Equal([LongType], asked.Context!.Value.MethodArguments.ToArray());
        Assert.Equal(method.Key, instance.Definition.Key);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstrainedInstanceBuilder(null!, new NamedSymbols("T")));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedInstanceBuilder(new RecordingInstanceResolver(), null!));
    }
}

public sealed class ConstrainedInstanceBinderTests
{
    private static readonly MethodDefinitionModel Declaration = Method(10, 20);

    private static FixedBuilder Builder() => new((method, _, _) => Instance(method, Named("Built")));

    [Fact]
    public void BindsTheImplementationOverTheTypeArgumentsOfTheCallsDeclaringTypeWhenTheCallIsTheImplementation()
    {
        var declaring = CliTypeIdentity.GenericInstantiation(Named("Interface"), [LongType]);
        var site = Site(
            implementation: Declaration,
            declaration: Declaration,
            operand: new CilOperand.MethodInstance(Instance(Declaration, declaring)));
        var builder = Builder();

        var bound = new ConstrainedInstanceBinder(builder).Bind(site);

        var built = Assert.Single(builder.Built);
        Assert.Same(Declaration, built.Method);
        Assert.Equal([LongType], built.TypeArguments.ToArray());
        Assert.Equal(site.MethodArguments.ToArray(), built.MethodArguments.ToArray());
        Assert.Equal(Declaration.Key, bound.Definition.Key);
    }

    [Fact]
    public void BindsTheImplementationOverTheConstrainedTypesArgumentsWhenItIsAnotherMethod()
    {
        var declaring = CliTypeIdentity.GenericInstantiation(Named("Interface"), [LongType]);
        var site = Site(declaration: Declaration, operand: new CilOperand.MethodInstance(Instance(Declaration, declaring)));
        var builder = Builder();

        new ConstrainedInstanceBinder(builder).Bind(site);

        Assert.Equal(site.TypeArguments.ToArray(), builder.Built.Single().TypeArguments.ToArray());
    }

    [Fact]
    public void BindsOverTheConstrainedTypesArgumentsWhenTheCallNamesNoInstance()
    {
        var site = Site(implementation: Declaration, declaration: Declaration, operand: new CilOperand.Entity(Declaration.Key));
        var builder = Builder();

        new ConstrainedInstanceBinder(builder).Bind(site);

        Assert.Equal(site.TypeArguments.ToArray(), builder.Built.Single().TypeArguments.ToArray());
    }

    [Fact]
    public void BindsOverTheConstrainedTypesArgumentsWhenTheCallsDeclaringTypeIsNotGeneric()
    {
        var site = Site(
            implementation: Declaration,
            declaration: Declaration,
            operand: new CilOperand.MethodInstance(Instance(Declaration, Named("Interface"))));
        var builder = Builder();

        new ConstrainedInstanceBinder(builder).Bind(site);

        Assert.Equal(site.TypeArguments.ToArray(), builder.Built.Single().TypeArguments.ToArray());
    }

    [Fact]
    public void RejectsAMissingBuilder() => Assert.Throws<ArgumentNullException>(() => new ConstrainedInstanceBinder(null!));
}
