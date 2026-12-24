// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class RuntimeTypeFactsClosurePlannerTests
{
    private static readonly AssemblyIdentity Assembly = new("Facts");
    private static readonly CliTypeIdentity Box = Named("Box");
    private static readonly CliTypeIdentity Argument = Named("Argument");
    private static readonly CliTypeIdentity Parent = Named("Parent");

    [Fact]
    public void InvalidDependenciesAndUninitializedSeedsAreRejected()
    {
        var fixture = new Fixture();
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeFactsClosurePlanner(null!, fixture, fixture, fixture, new NullableTypeResolver()));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeFactsClosurePlanner(fixture, null!, fixture, fixture, new NullableTypeResolver()));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeFactsClosurePlanner(fixture, fixture, null!, fixture, new NullableTypeResolver()));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeFactsClosurePlanner(fixture, fixture, fixture, null!, new NullableTypeResolver()));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeFactsClosurePlanner(fixture, fixture, fixture, fixture, null!));
        Assert.Throws<ArgumentException>(() => Plan(fixture.Create(), default, false));
        Assert.Empty(Plan(fixture.Create(), [], true));
        Assert.Empty(fixture.BaseRequests);
    }

    [Fact]
    public void OrdinaryFactsPreserveBaseRootsWithoutRetainingGenericArguments()
    {
        var fixture = new Fixture();
        var closed = CliTypeIdentity.GenericInstantiation(Box, [Argument]);
        fixture.Bases[Argument] = Parent;
        var roots = Plan(fixture.Create(), [closed], false);
        Assert.Equal([Parent], roots.ToArray());
        Assert.Contains(Argument, fixture.BaseRequests);
        Assert.DoesNotContain(Argument, roots);
        Assert.DoesNotContain(Box, roots);
    }

    [Fact]
    public void GenericDemandRetainsNestedArgumentsAndArrayElements()
    {
        var fixture = new Fixture();
        var number = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
        var inner = CliTypeIdentity.GenericInstantiation(Box, [number]);
        var array = CliTypeIdentity.SzArray(inner);
        var outer = CliTypeIdentity.GenericInstantiation(Box, [array]);
        var roots = Plan(fixture.Create(), [outer, outer], true);
        Assert.Equal(4, roots.Length);
        Assert.True(roots.ToHashSet().SetEquals([outer, array, inner, number]));
        Assert.DoesNotContain(Box, roots);
    }

    [Fact]
    public void ElementModifiersRetainTheirOwnAndElementIdentities()
    {
        var fixture = new Fixture();
        var pointer = CliTypeIdentity.UnmanagedPointer(Argument);
        var reference = CliTypeIdentity.ManagedByReference(pointer);
        var roots = Plan(fixture.Create(), [reference], true);
        Assert.True(roots.ToHashSet().SetEquals([reference, pointer, Argument]));
    }

    [Fact]
    public void OpenDefinitionsAndParametersDoNotExpandTheirHierarchy()
    {
        var fixture = new Fixture();
        fixture.Open.Add(Box);
        var parameter = CliTypeIdentity.GenericParameter(false, 0);
        var constructed = CliTypeIdentity.GenericInstantiation(Box, [parameter]);
        Assert.Equal([Box], Plan(fixture.Create(), [Box, parameter, constructed], true).ToArray());
        Assert.Empty(fixture.BaseRequests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenBaseTypesAreNotRetained(bool parameter)
    {
        var fixture = new Fixture();
        fixture.Open.Add(Box);
        fixture.Bases[Argument] = parameter ? CliTypeIdentity.GenericParameter(false, 0) : Box;
        Assert.Empty(Plan(fixture.Create(), [Argument], false));
        Assert.Equal([Argument], fixture.BaseRequests);
    }

    // DeclaringType can return the enclosing definition of any registered nested type, and that
    // definition's own enclosing one; without the demand they stay out.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclaringDemandRetainsEveryEnclosingDefinition(bool declaring)
    {
        var fixture = new Fixture();
        fixture.Nested[Argument] = Parent;
        fixture.Nested[Parent] = Box;
        fixture.Open.Add(Box);

        var roots = Plan(fixture.Create(), [Argument], false, declaring);

        Assert.Equal(declaring, roots.ToHashSet().SetEquals([Parent, Box]));
        Assert.Equal(!declaring, roots.IsEmpty);
    }

    // GetGenericTypeDefinition can return the open definition of any registered instantiation.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefinitionDemandRetainsEveryInstantiationsDefinition(bool definitions)
    {
        var fixture = new Fixture();
        fixture.Open.Add(Box);
        var closed = CliTypeIdentity.GenericInstantiation(Box, [Argument]);

        var roots = Plan(fixture.Create(), [closed], false, includeGenericDefinitions: definitions);

        Assert.Equal(definitions, roots.Contains(Box));
        Assert.Equal(!definitions, roots.IsEmpty);
    }

    // GetElementType can return the element of any registered array, pointer or by-reference type.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ElementDemandRetainsEveryElement(bool elements)
    {
        var fixture = new Fixture();
        var array = CliTypeIdentity.Array(Argument, 2);
        var pointer = CliTypeIdentity.UnmanagedPointer(Parent);
        var reference = CliTypeIdentity.ManagedByReference(Box);
        var list = CliTypeIdentity.SzArray(array);

        var roots = Plan(fixture.Create(), [list, pointer, reference], false, includeElementTypes: elements);

        Assert.Equal(elements, roots.ToHashSet().SetEquals([array, Argument, Parent, Box]));
        Assert.Equal(!elements, roots.IsEmpty);
    }

    [Fact]
    public void DuplicateSeedsAndHierarchyCyclesTerminate()
    {
        var fixture = new Fixture();
        fixture.Bases[Argument] = Parent;
        fixture.Bases[Parent] = Argument;
        var roots = Plan(fixture.Create(), [Argument, Argument], false);
        Assert.True(roots.ToHashSet().SetEquals([Argument, Parent]));
        Assert.Equal(2, fixture.BaseRequests.Count);
    }

    // A closure planned against what an earlier plan with the same reads visited plans only what its new seeds reach,
    // and requires what a plan of all the seeds at once does.
    [Fact]
    public void AGrowingClosurePlansOnlyWhatItsNewSeedsReach()
    {
        var fixture = new Fixture();
        var derived = Named("Derived");
        var other = Named("Other");
        var otherBase = Named("OtherBase");
        fixture.Bases[derived] = Parent;
        fixture.Bases[other] = otherBase;
        fixture.Interfaces[other] = [Named("IOther")];
        var planner = fixture.Create();
        var reads = new RuntimeTypeFactReads(GenericArguments: true, Interfaces: true);
        var known = new RuntimeTypeFactsClosure(reads);

        var first = planner.Plan([derived], known);
        fixture.BaseRequests.Clear();
        var second = planner.Plan([derived, other], known);

        Assert.True(first.ToHashSet().SetEquals([derived, Parent]));
        Assert.True(second.ToHashSet().SetEquals([other, otherBase, Named("IOther")]));
        Assert.DoesNotContain(derived, fixture.BaseRequests);
        Assert.True(known.Required.SetEquals(planner.Plan([derived, other], reads)));
        Assert.Empty(planner.Plan([other, derived], known));
        Assert.Throws<ArgumentNullException>(() => planner.Plan([derived], (RuntimeTypeFactsClosure)null!));
    }

    // GetInterfaces returns the interfaces a type and its base types declare, and those interfaces' own; an open
    // interface is never a runtime type. None of them is required unless the program reads interfaces.
    [Fact]
    public void InterfaceReadsRequireTheInterfacesOfEveryTypeAndItsBases()
    {
        var fixture = new Fixture();
        var derived = Named("Derived");
        var parent = Named("Parent");
        var declared = Named("IDeclared");
        var inherited = Named("IInherited");
        var baseInterface = Named("IBase");
        var open = CliTypeIdentity.GenericInstantiation(Named("IOpen`1"), [CliTypeIdentity.GenericParameter(false, 0)]);
        fixture.Bases[derived] = parent;
        fixture.Interfaces[derived] = [declared, open];
        fixture.Interfaces[parent] = [inherited];
        fixture.Interfaces[declared] = [baseInterface];
        var planner = fixture.Create();

        var roots = planner.Plan([derived], new RuntimeTypeFactReads(Interfaces: true));

        Assert.True(roots.ToHashSet().SetEquals([parent, declared, inherited, baseInterface]));
        Assert.True(planner.Plan([derived], new RuntimeTypeFactReads()).ToHashSet().SetEquals([parent]));
    }

    // IsAssignableFrom compares a Nullable<T> target's candidate with T: every closed Nullable<T> keeps its T, and an
    // open one keeps nothing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullableDemandRetainsEveryClosedNullablesUnderlyingType(bool nullable)
    {
        var fixture = new Fixture();
        var definition = CliTypeIdentity.Named(new AssemblyIdentity("System.Private.CoreLib"), "System", "Nullable`1", true);
        var closed = CliTypeIdentity.GenericInstantiation(definition, [Argument]);
        var open = CliTypeIdentity.GenericInstantiation(definition, [CliTypeIdentity.GenericParameter(false, 0)]);

        var roots = fixture.Create().Plan([closed, open, Box], new RuntimeTypeFactReads(NullableUnderlyingTypes: nullable));

        Assert.Equal(nullable ? [Argument] : [], roots.ToArray());
    }

    private static ImmutableArray<CliTypeIdentity> Plan<TPlanner>(TPlanner planner,
        ImmutableArray<CliTypeIdentity> seeds, bool includeGenericArguments, bool includeDeclaringTypes = false,
        bool includeGenericDefinitions = false, bool includeElementTypes = false)
        where TPlanner : IRuntimeTypeFactsClosurePlanner =>
        planner.Plan(seeds, new RuntimeTypeFactReads(
            includeGenericArguments, includeDeclaringTypes, includeGenericDefinitions, includeElementTypes));

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, false);

    private sealed class Fixture : IBaseTypeResolver, ITypeDefinitionResolver, ITypeIdentityResolver,
        IImplementedInterfaceResolver
    {
        internal Dictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> Interfaces { get; } = [];
        public ImmutableArray<CliTypeIdentity> GetInterfaces(CliTypeIdentity type) => Interfaces.GetValueOrDefault(type, []);
        internal Dictionary<CliTypeIdentity, CliTypeIdentity> Bases { get; } = [];
        internal Dictionary<CliTypeIdentity, CliTypeIdentity> Nested { get; } = [];
        internal HashSet<CliTypeIdentity> Open { get; } = [];
        internal List<CliTypeIdentity> BaseRequests { get; } = [];
        private readonly List<CliTypeIdentity> _keys = [];
        internal RuntimeTypeFactsClosurePlanner Create() => new RuntimeTypeFactsClosurePlanner(this, this, this, this, new NullableTypeResolver());
        public CliTypeIdentity GetTypeIdentity(EntityKey type) => _keys[type.MetadataToken];
        public CliTypeIdentity? Resolve(CliTypeIdentity type)
        {
            BaseRequests.Add(type);
            return Bases.GetValueOrDefault(type);
        }
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type) =>
            new(new(Assembly, 1), "Fixture", "Type", false, [], [])
            {
                GenericArity = Open.Contains(type) ? 1 : 0,
                DeclaringType = Nested.TryGetValue(type, out var declaring) ? Key(declaring) : null,
            };

        private EntityKey Key(CliTypeIdentity type)
        {
            _keys.Add(type);
            return new EntityKey(Assembly, _keys.Count - 1);
        }
    }
}
