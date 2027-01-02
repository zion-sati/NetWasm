// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A program in which Square, nested in Outer, derives from Shape, which implements IShape, and Box<T> derives from BoxBase<T>.
public sealed class TypeObjectProducibilityAnalyzerFactoryTests
{
    private static readonly EntityKey OuterKey = new(Assembly, 0x02000020);
    private static readonly CliTypeIdentity Box = Named("Box`1");
    private static readonly CliTypeIdentity BoxBase = Named("BoxBase`1");
    private static readonly MethodInstanceModel Lookup = Method("System.Type", "FindConstructedType", 0x30);

    [Fact]
    public void AnAllocatedTypesFactsAreReadFromTheSnapshot()
    {
        var program = ProgramOf() with
        {
            AllocatedTypes = [Named("Square")],
            RequiresInterfaces = true,
            RequiresDeclaringTypes = true,
            RequiresNullableUnderlyingTypes = true,
        };

        var producible = Factory().Create(EmissionFixtures.Snapshot).Producible(program)!;

        Assert.All(["Square", "Shape", "IShape", "Outer", "Underlying"], name => Assert.True(producible.Contains(Named(name)), name));
        Assert.False(producible.Contains(Named("Circle")));
        Assert.False(producible.Contains(CliTypeIdentity.GenericInstantiation(Box, [Named("Square")])));
    }

    // The body names the lookup by its token, which only the snapshot's methods tell apart from any other call.
    [Fact]
    public void ALookupCalledByItsTokenMakesItsDefinitionsInstantiations()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Box)),
            Instruction(1, CilOperation.MaterializeType, new CilOperand.TypeIdentity(Box)),
            Instruction(2, CilOperation.Call, new CilOperand.Entity(Lookup.Definition.Key)),
            Instruction(3, CilOperation.Return));
        var program = ProgramOf(Managed(Method("Fixture.Owner", "Find", 1), body), Managed(Lookup, Body(Instruction(0, CilOperation.Return))));

        var producible = Factory().Create(EmissionFixtures.Snapshot).Producible(program)!;

        Assert.True(producible.Contains(CliTypeIdentity.GenericInstantiation(Box, [Named("Square")])));
        Assert.True(producible.Contains(CliTypeIdentity.GenericInstantiation(BoxBase, [Named("Square")])));
        Assert.False(producible.Contains(CliTypeIdentity.GenericInstantiation(Named("Other`1"), [Named("Square")])));
    }

    [Fact]
    public void ASnapshotIsRequired() => Assert.Throws<ArgumentNullException>("metadata", () => Factory().Create(null!));

    // Every service is made from the snapshot that is given, and the base types from the three services they take.
    private static TypeObjectProducibilityAnalyzerFactory Factory()
    {
        var finder = EmissionFixtures.Fake<ITypeFinder>((_, _) => null);
        var baseIdentities = EmissionFixtures.Fake<IBaseTypeIdentityResolver>((_, _) => null);
        var identities = EmissionFixtures.Fake<ITypeIdentityResolver>((_, arguments) => arguments[0]!.Equals(OuterKey) ? Named("Outer") : null);
        var bases = EmissionFixtures.Fake<IBaseTypeResolver>((_, arguments) => arguments[0] switch
        {
            CliTypeIdentity type when type == Named("Square") => Named("Shape"),
            CliTypeIdentity { Shape: CliTypeShape.GenericInstantiation } type when type.ElementType == Box =>
                CliTypeIdentity.GenericInstantiation(BoxBase, type.TypeArguments),
            _ => null,
        });
        return new(
            FromSnapshot<ITypeFinderFactory>(finder),
            FromSnapshot<ITypeIdentityResolverFactory>(identities),
            FromSnapshot<ITypeDefinitionResolverFactory>(EmissionFixtures.Fake<ITypeDefinitionResolver>((_, arguments) => Definition((CliTypeIdentity)arguments[0]!))),
            FromSnapshot<IBaseTypeIdentityResolverFactory>(baseIdentities),
            EmissionFixtures.Fake<IBaseTypeResolverFactory>((_, arguments) =>
            {
                Assert.Equal([finder, identities, baseIdentities], arguments);
                return bases;
            }),
            FromSnapshot<IImplementedInterfaceResolverFactory>(EmissionFixtures.Fake<IImplementedInterfaceResolver>((_, arguments) =>
                arguments[0]!.Equals(Named("Shape")) ? ImmutableArray.Create(Named("IShape")) : ImmutableArray<CliTypeIdentity>.Empty)),
            EmissionFixtures.Fake<INullableTypeResolver>((_, arguments) => arguments[0]!.Equals(Named("Square")) ? Named("Underlying") : null),
            FromSnapshot<IMethodRepositoryFactory>(EmissionFixtures.Fake<IMethodRepository>((_, arguments) =>
                arguments[0]!.Equals(Lookup.Definition.Key) ? Lookup.Definition : throw new InvalidOperationException("No other method is called."))),
            FromSnapshot<IMethodInstanceResolverFactory>(EmissionFixtures.Fake<IMethodInstanceResolver>((_, arguments) =>
            {
                Assert.Equal([Lookup.Definition.Key.Assembly, Lookup.Definition.Key.MetadataToken, "the lookup"], arguments[..3]);
                return Lookup;
            })),
            FromSnapshot<ISymbolFormatterFactory>(EmissionFixtures.Fake<ISymbolFormatter>((_, _) => "the lookup")),
            new CalledMethodResolverFactory());
    }

    private static T FromSnapshot<T>(object service) where T : class => EmissionFixtures.Fake<T>((_, arguments) =>
    {
        Assert.Same(EmissionFixtures.Snapshot, Assert.Single(arguments));
        return service;
    });

    private static TypeDefinitionModel Definition(CliTypeIdentity type) => new(new(Assembly, 0x02000010), "Fixture", "Any", false, [], [])
    {
        GenericArity = type == Box || type == BoxBase ? 1 : 0,
        DeclaringType = type == Named("Square") ? OuterKey : null,
    };
}
