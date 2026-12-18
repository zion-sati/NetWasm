// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors;

public sealed class UnsafeAccessorGenericArgumentValidatorTests
{
    private static readonly AssemblyIdentity Assembly = new("Test");
    private static readonly TypeDefinitionModel Definition = new(new(Assembly, 0x02000001), "Test", "Pair`2", false, [], [])
    {
        GenericArity = 2,
    };
    private static readonly CliTypeIdentity First = CliTypeIdentity.Named(Assembly, "Test", "First", false);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(Assembly, "Test", "Second", true);
    private static readonly CliTypeIdentity Constraint = CliTypeIdentity.Named(Assembly, "Test", "IConstraint`1", false);
    private static readonly MethodDefinitionModel Accessor = new(new(Assembly, 0x06000001), new(Assembly, 0x02000002),
        "Access", true, MethodSignatureModel.Create(CliValueKind.Void), 0);

    // Each parameter's constraint types are instantiated with the arguments before each argument is checked.
    [Fact]
    public void ChecksEachArgumentAgainstItsParametersInstantiatedConstraints()
    {
        var fixture = new Fixture();
        var validator = fixture.Create();
        Assert.True(validator.Admits(Definition, [First, Second], new(Assembly) { Accessor = Accessor }));

        Assert.Equal(2, fixture.Checks.Count);
        Assert.Equal(First, fixture.Checks[0].Argument);
        Assert.Equal(GenericParameterAttributes.ReferenceTypeConstraint, fixture.Checks[0].Required.Attributes);
        Assert.Equal([CliTypeIdentity.GenericInstantiation(Constraint, [Second])], fixture.Checks[0].Required.Types);
        Assert.Equal(Second, fixture.Checks[1].Argument);
        Assert.Empty(fixture.Checks[1].Required.Types);
        // The accessor has no type parameters, so its constraints are not read.
        Assert.Empty(fixture.AccessorReads);
        Assert.All(fixture.Checks, check =>
        {
            Assert.Empty(check.Accessor.TypeParameters);
            Assert.Empty(check.Accessor.MethodParameters);
        });
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void ReadsTheConstraintsOfAnAccessorWithTypeParameters(int typeArity, int methodArity)
    {
        var fixture = new Fixture();
        var variable = CliTypeIdentity.GenericInstantiation(Constraint, [CliTypeIdentity.GenericParameter(true, 0)]);
        Assert.True(fixture.Create().Admits(Definition, [variable, Second],
            new(Assembly) { Accessor = Accessor, TypeArity = typeArity, MethodArity = methodArity }));
        Assert.Equal([Accessor], fixture.AccessorReads);
        Assert.All(fixture.Checks, check => Assert.Same(fixture.AccessorConstraints, check.Accessor));
        // Without an accessor there are no type parameters to read.
        var without = new Fixture();
        Assert.True(without.Create().Admits(Definition, [variable, Second], new(Assembly) { TypeArity = 1 }));
        Assert.Empty(without.AccessorReads);
    }

    [Fact]
    public void StopsAtTheFirstArgumentThatFails()
    {
        var fixture = new Fixture { Refuse = First };
        Assert.False(fixture.Create().Admits(Definition, [First, Second], new(Assembly)));
        Assert.Single(fixture.Checks);
    }

    [Fact]
    public void RequiresOneArgumentForEachParameterAndItsModels()
    {
        var validator = new Fixture().Create();
        Assert.Throws<ArgumentException>(() => validator.Admits(Definition, [First], new(Assembly)));
        Assert.Throws<ArgumentNullException>(() => validator.Admits(null!, [First, Second], new(Assembly)));
        Assert.Throws<ArgumentNullException>(() => validator.Admits(Definition, [First, Second], null!));
    }

    private sealed class Fixture : IUnsafeAccessorConstraintReader, IUnsafeAccessorConstraintValidator
    {
        internal List<MethodDefinitionModel> AccessorReads { get; } = [];
        internal List<(UnsafeAccessorGenericConstraints Accessor, UnsafeAccessorGenericParameterConstraints Required, CliTypeIdentity Argument)> Checks { get; } = [];
        internal UnsafeAccessorGenericConstraints AccessorConstraints { get; } = new([], [new(GenericParameterAttributes.None, [])]);
        internal CliTypeIdentity? Refuse { get; init; }

        internal IUnsafeAccessorGenericArgumentValidator Create() => ThroughContract(new UnsafeAccessorGenericArgumentValidator(this, this));
        private static IUnsafeAccessorGenericArgumentValidator ThroughContract(IUnsafeAccessorGenericArgumentValidator validator) => validator;

        public UnsafeAccessorGenericConstraints Read(MethodDefinitionModel method)
        {
            AccessorReads.Add(method);
            return AccessorConstraints;
        }

        public ImmutableArray<UnsafeAccessorGenericParameterConstraints> Read(TypeDefinitionModel type)
        {
            Assert.Same(Definition, type);
            return
            [
                new(GenericParameterAttributes.ReferenceTypeConstraint,
                    [CliTypeIdentity.GenericInstantiation(Constraint, [CliTypeIdentity.GenericParameter(false, 1)])]),
                new(GenericParameterAttributes.None, []),
            ];
        }

        public bool Validate(UnsafeAccessorGenericConstraints accessor, UnsafeAccessorGenericConstraints target) =>
            throw new NotSupportedException();

        public bool Validate(UnsafeAccessorGenericConstraints accessor, UnsafeAccessorGenericParameterConstraints required,
            CliTypeIdentity argument)
        {
            Checks.Add((accessor, required, argument));
            return !argument.Equals(Refuse);
        }
    }
}
