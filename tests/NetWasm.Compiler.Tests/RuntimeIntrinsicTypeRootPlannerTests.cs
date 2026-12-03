// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

public sealed class RuntimeIntrinsicTypeRootPlannerTests
{
    [Theory]
    [InlineData(RuntimeIntrinsic.NullableGetUnderlyingType)]
    [InlineData(RuntimeIntrinsic.ArraySetValue)]
    public void NullableInspectionRetainsUnderlyingMetadataWithoutAllocations(RuntimeIntrinsic intrinsic)
    {
        var fixture = new Fixture();
        var underlying = fixture.Enum("State");
        var nullable = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"),
                "System", "Nullable`1", isValueType: true), [underlying]);
        var unrelated = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Fixture.Assembly, "Fixtures", "Box`1", isValueType: false),
            [underlying]);
        var planner = fixture.CreatePlanner();

        var noDemand = planner.Plan([fixture.Method(null)], [nullable, unrelated]);
        var plan = planner.Plan([fixture.Method(intrinsic)],
            [unrelated, nullable, nullable]);

        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty, noDemand);
        Assert.Equal(underlying, Assert.Single(plan.RuntimeTypes));
        Assert.Empty(plan.AllocatedTypes);
        Assert.Empty(fixture.DefinitionRequests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TypeBasedValuesRetainExactArraysAndBoxElementsOnlyOnDemand(bool boxElements)
    {
        var fixture = new Fixture();
        var first = fixture.Enum("First");
        var second = fixture.Enum("Second");
        var underlying = fixture.Definitions[first].EnumUnderlyingType;
        var methods = new List<MethodInstanceModel> { fixture.Method(RuntimeIntrinsic.EnumGetValues) };
        if (boxElements)
        {
            methods.Add(fixture.Method(RuntimeIntrinsic.ArrayGetValue));
        }
        var planner = fixture.CreatePlanner();

        var plan = planner.Plan(methods, [second, first, first]);
        var reordered = planner.Plan(methods.AsEnumerable().Reverse(), [first, second]);

        CliTypeIdentity[] elements = [first, second, underlying];
        var arrays = elements.Select(CliTypeIdentity.SzArray).ToArray();
        AssertTypes(elements.Concat(arrays), plan.RuntimeTypes);
        AssertTypes(boxElements ? arrays.Concat(elements) : arrays, plan.AllocatedTypes);
        Assert.Equal<CliTypeIdentity>(plan.RuntimeTypes, reordered.RuntimeTypes);
        Assert.Equal<CliTypeIdentity>(plan.AllocatedTypes, reordered.AllocatedTypes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosedNestedEnumsRetainSeparateArrayAndBoxIdentities(bool boxElements)
    {
        var fixture = new Fixture();
        var definition = fixture.Enum("Outer`1+Code", genericArity: 1);
        var first = fixture.Close(definition, CliTypeIdentity.FromStackKind(CliValueKind.I4));
        var second = fixture.Close(definition, CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));
        var methods = new List<MethodInstanceModel> { fixture.Method(RuntimeIntrinsic.EnumGetValues) };
        if (boxElements)
        {
            methods.Add(fixture.Method(RuntimeIntrinsic.ArrayGetValue));
        }

        var plan = fixture.CreatePlanner().Plan(methods, [definition, first, second]);

        CliTypeIdentity[] elements = [first, second, fixture.Definitions[definition].EnumUnderlyingType];
        var arrays = elements.Select(CliTypeIdentity.SzArray).ToArray();
        AssertTypes(elements.Concat(arrays), plan.RuntimeTypes);
        AssertTypes(boxElements ? arrays.Concat(elements) : arrays, plan.AllocatedTypes);
        Assert.DoesNotContain(definition, plan.AllocatedTypes);
        Assert.DoesNotContain(CliTypeIdentity.SzArray(definition), plan.RuntimeTypes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenEnumDefinitionsRetainOnlyConcreteUnderlyingArrays(bool boxElements)
    {
        var fixture = new Fixture();
        var definition = fixture.Enum("Outer`1+Code", genericArity: 1);
        var underlying = fixture.Definitions[definition].EnumUnderlyingType;
        var methods = new List<MethodInstanceModel> { fixture.Method(RuntimeIntrinsic.EnumGetValues) };
        if (boxElements)
        {
            methods.Add(fixture.Method(RuntimeIntrinsic.ArrayGetValue));
        }

        var plan = fixture.CreatePlanner().Plan(methods, [definition]);

        var array = CliTypeIdentity.SzArray(underlying);
        AssertTypes([underlying, array], plan.RuntimeTypes);
        AssertTypes(boxElements ? [underlying, array] : [array], plan.AllocatedTypes);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void GenericValuesRetainOnlyTheRequestedClosedResult(bool underlyingResult, bool boxElements)
    {
        var fixture = new Fixture();
        var definition = fixture.Enum("Outer`1+Code", genericArity: 1);
        var closed = fixture.Close(definition, CliTypeIdentity.FromStackKind(CliValueKind.I4));
        var unrelated = fixture.Enum("Unrelated");
        var methods = new List<MethodInstanceModel>
        {
            fixture.Method(RuntimeIntrinsic.EnumGetValues, [closed], underlyingResult),
        };
        if (boxElements)
        {
            methods.Add(fixture.Method(RuntimeIntrinsic.ArrayGetValue));
        }

        var plan = fixture.CreatePlanner().Plan(methods, [definition, closed, unrelated]);

        var element = underlyingResult ? fixture.Definitions[closed].EnumUnderlyingType : closed;
        var array = CliTypeIdentity.SzArray(element);
        AssertTypes([element, array], plan.RuntimeTypes);
        AssertTypes(boxElements ? [element, array] : [array], plan.AllocatedTypes);
        Assert.Equal(closed, Assert.Single(fixture.DefinitionRequests));
    }

    [Fact]
    public void ArrayCreationUsesExplicitSeedsOnlyAndIsDemandDriven()
    {
        var fixture = new Fixture();
        var planner = fixture.CreatePlanner();
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var array = CliTypeIdentity.SzArray(integer);
        var generated = CliTypeIdentity.SzArray(array);
        var absent = planner.Plan([fixture.Method(null)], [integer, array, generated], [integer, array]);
        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty, absent);
        var method = fixture.Method(RuntimeIntrinsic.ArrayCreateInstance);
        var plan = planner.Plan([method], [integer, array, generated], [integer, array]);
        // An array seed is a reference element, which the shared array serves.
        AssertTypes([integer, array], plan.RuntimeTypes);
        AssertTypes([array], plan.AllocatedTypes);
        Assert.DoesNotContain(CliTypeIdentity.SzArray(generated), plan.RuntimeTypes);
        var repeated = planner.Plan([method], plan.RuntimeTypes, [integer, array]);
        Assert.Equal<CliTypeIdentity>(plan.RuntimeTypes, repeated.RuntimeTypes);
        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty, planner.Plan([method], [integer]));
    }

    // CreateInstance of a reference element the program has no array type of makes the shared array, one type for
    // every such element; a value element needs its own array, which only the value types the program names by token
    // get. Nothing is planned per reference type, nor from type-fact reads.
    [Fact]
    public void ArrayCreationRootsTheSharedArrayAndNamedValueArraysOnly()
    {
        var fixture = new Fixture();
        var planner = fixture.CreatePlanner();
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I8);
        var reference = fixture.Type("Service");
        var value = fixture.Type("Point", isValue: true);
        var create = fixture.Method(RuntimeIntrinsic.ArrayCreateInstance);
        var shared = fixture.Method(RuntimeIntrinsic.ArrayCreateSharedInstance);

        var plan = planner.Plan([create, shared], [reference, value, integer], [reference, value, integer]);

        Assert.Contains(Shapes.Vector, plan.AllocatedTypes);
        Assert.Contains(CliTypeIdentity.SzArray(integer), plan.AllocatedTypes);
        Assert.Contains(CliTypeIdentity.SzArray(value), plan.AllocatedTypes);
        Assert.DoesNotContain(CliTypeIdentity.SzArray(reference), plan.RuntimeTypes);
        Assert.DoesNotContain(Shapes.Ranked(2), plan.RuntimeTypes);

        // A value type the program does not name by token gets no array; the shared array is rooted only where the
        // shared creation is reached.
        var unnamed = planner.Plan([create], [reference, value], [reference]);
        Assert.DoesNotContain(CliTypeIdentity.SzArray(value), unnamed.RuntimeTypes);
        Assert.DoesNotContain(Shapes.Vector, unnamed.RuntimeTypes);
    }

    // MakeArrayType allocates nothing: it roots the shared shapes' types, which CoreLib answers for an element the
    // program has no array type of, the vector for MakeArrayType() and ranks one to three for MakeArrayType(rank).
    [Fact]
    public void MakeArrayTypeRootsTheSharedShapesWithoutAllocatingThem()
    {
        var fixture = new Fixture();
        var planner = fixture.CreatePlanner();
        var argument = CliTypeIdentity.FromStackKind(CliValueKind.I8);
        var sequence = fixture.Close(fixture.Enum("Sequence`1", genericArity: 1), argument);

        var vector = planner.Plan([fixture.TypeMethod("MakeArrayType")], [sequence], [sequence]);
        var ranked = planner.Plan([fixture.TypeMethod("MakeArrayType", CliValueKind.I4)], [sequence], [sequence]);

        AssertTypes([Shapes.Vector], vector.RuntimeTypes);
        Assert.Empty(vector.AllocatedTypes);
        AssertTypes([Shapes.Ranked(1), Shapes.Ranked(2), Shapes.Ranked(3)], ranked.RuntimeTypes);
        Assert.Empty(ranked.AllocatedTypes);
        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty,
            planner.Plan([fixture.TypeMethod("MakeByRefType")], [sequence], [sequence]));
    }

    // Creation with a rank allocates the shared rectangular shapes (and with bounds T[*]) where the shared creation is
    // reached.
    [Fact]
    public void RankedSharedCreationAllocatesTheRankedSharedShapes()
    {
        var fixture = new Fixture();
        var planner = fixture.CreatePlanner();
        var shared = fixture.Method(RuntimeIntrinsic.ArrayCreateSharedInstance);

        var rectangular = planner.Plan([fixture.Method(RuntimeIntrinsic.ArrayCreateRectangularInstance), shared], [], []);
        var bounded = planner.Plan([fixture.Method(RuntimeIntrinsic.ArrayCreateBoundedInstance), shared], [], []);

        AssertTypes([Shapes.Ranked(2), Shapes.Ranked(3)], rectangular.AllocatedTypes);
        AssertTypes([Shapes.Ranked(1), Shapes.Ranked(2), Shapes.Ranked(3)], bounded.AllocatedTypes);
    }

    [Fact]
    public void RectangularCreationRootsRanksTwoAndThreeFromSeedsOnDemand()
    {
        var fixture = new Fixture();
        var planner = fixture.CreatePlanner();
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var vector = CliTypeIdentity.SzArray(integer);
        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty,
            planner.Plan([fixture.Method(RuntimeIntrinsic.ArrayCreateInstance)], [integer], []));

        var plan = planner.Plan([fixture.Method(RuntimeIntrinsic.ArrayCreateRectangularInstance)],
            [integer], [integer]);

        AssertTypes([integer, CliTypeIdentity.Array(integer, 2), CliTypeIdentity.Array(integer, 3)],
            plan.RuntimeTypes);
        AssertTypes([CliTypeIdentity.Array(integer, 2), CliTypeIdentity.Array(integer, 3)], plan.AllocatedTypes);
        Assert.DoesNotContain(vector, plan.AllocatedTypes);
        Assert.Empty(plan.InitializedTypes);

        // Only creation with lower bounds makes a rank-one array with lower bounds.
        var bounded = planner.Plan([fixture.Method(RuntimeIntrinsic.ArrayCreateBoundedInstance)], [integer], [integer]);
        AssertTypes([CliTypeIdentity.Array(integer, 1), CliTypeIdentity.Array(integer, 2),
            CliTypeIdentity.Array(integer, 3)], bounded.AllocatedTypes);
    }

    [Fact]
    public void ClassConstructorDemandInitializesClosedNamedHandleSeedsOnly()
    {
        var fixture = new Fixture();
        var planner = fixture.CreatePlanner();
        var named = CliTypeIdentity.Named(Fixture.Assembly, "Fixtures", "Registrant", isValueType: false);
        var definition = fixture.Enum("Generic`1", genericArity: 1);
        var closed = fixture.Close(definition, CliTypeIdentity.FromStackKind(CliValueKind.I4));
        var open = CliTypeIdentity.GenericInstantiation(definition, [CliTypeIdentity.GenericParameter(false, 0)]);
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        ImmutableArray<CliTypeIdentity> seeds = [named, closed, open, integer,
            CliTypeIdentity.SzArray(named), named];
        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty,
            planner.Plan([fixture.Method(null)], [named], typeHandleSeeds: seeds));

        var plan = planner.Plan([fixture.Method(RuntimeIntrinsic.RunClassConstructor)], [named],
            typeHandleSeeds: seeds);

        AssertTypes([closed, named], plan.InitializedTypes);
        Assert.Empty(plan.RuntimeTypes);
        Assert.Empty(plan.AllocatedTypes);
        Assert.Empty(fixture.DefinitionRequests);
    }

    [Fact]
    public void UninitializedObjectDemandAdmitsCreatableNamedAndAllocatedTypes()
    {
        var fixture = new Fixture();
        var plain = fixture.Type("Plain");
        var abstractType = fixture.Type("Abstract", isAbstract: true);
        var interfaceType = fixture.Type("Interface", isInterface: true);
        var byRefLike = fixture.Type("RefStruct", isValue: true, byRefLike: true);
        var value = fixture.Type("Value", isValue: true);
        var generic = fixture.Type("Generic`1", genericArity: 1);
        var closed = fixture.Close(generic, plain);
        var integer = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
        var nullable = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "Nullable`1", isValueType: true),
            [integer]);
        ImmutableArray<CliTypeIdentity> seeds = [plain, abstractType, interfaceType, byRefLike, generic, closed,
            text, nullable, CliTypeIdentity.SzArray(plain), CliTypeIdentity.FromStackKind(CliValueKind.Void),
            fixture.Close(generic, CliTypeIdentity.GenericParameter(method: false, 0))];
        var planner = fixture.CreatePlanner();
        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty, planner.Plan([fixture.Method(null)], [], seeds, [value]));

        var plan = planner.Plan([fixture.Method(RuntimeIntrinsic.AllocateUninitializedObject)], [], seeds, [value]);

        AssertTypes([plain, closed, integer, value], plan.UninitializedObjectTypes);
        Assert.Empty(plan.StructMarshallingTypes);
        Assert.Empty(plan.RuntimeTypes);
        Assert.Empty(plan.AllocatedTypes);
    }

    [Theory]
    [InlineData(RuntimeIntrinsic.StructMarshallingData, false)]
    [InlineData(RuntimeIntrinsic.StructMarshallingFieldNames, true)]
    public void StructureMarshallingDemandAdmitsNonGenericNamedAndAllocatedValueTypes(
        RuntimeIntrinsic intrinsic,
        bool fieldNames)
    {
        var fixture = new Fixture();
        var plain = fixture.Type("Plain");
        var value = fixture.Type("Value", isValue: true);
        var boxed = fixture.Type("Boxed", isValue: true);
        var allocatedClass = fixture.Type("Allocated");
        // A sequential class the program allocates is a formatted class; an interface never is.
        var formatted = fixture.Type("Formatted", layout: CliTypeLayoutKind.Sequential);
        var sequentialInterface = fixture.Type("ISequential", isInterface: true, layout: CliTypeLayoutKind.Sequential);
        var generic = fixture.Type("Generic`1", isValue: true, genericArity: 1);
        var closed = fixture.Close(generic, value);
        var integer = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

        var plan = fixture.CreatePlanner().Plan([fixture.Method(intrinsic)], [],
            [plain, value, closed, integer, text, value], [boxed, allocatedClass, formatted, sequentialInterface]);

        AssertTypes([boxed, formatted, plain, value, integer], plan.StructMarshallingTypes);
        Assert.Equal(fieldNames, plan.StructMarshallingFieldNames);
        Assert.Empty(plan.UninitializedObjectTypes);
    }

    // The types a structure's fields reach have descriptors too; PtrToStructure creates the embedded classes, and
    // fills each structure array's elements through their boxed values, so the arrays and boxes are rooted.
    [Fact]
    public void TheTypesStructureFieldsReachAreMarshalledAndCreatable()
    {
        var fixture = new Fixture();
        var holder = fixture.Type("Holder", isValue: true);
        var embedded = fixture.Type("Embedded");
        var element = fixture.Type("Element", isValue: true);

        var shade = fixture.Type("Shade", isValue: true);
        var plan = fixture.CreatePlanner(new([element, embedded], [embedded], [element]) { EnumArrayElements = [shade] })
            .Plan([fixture.Method(RuntimeIntrinsic.StructMarshallingData)], [], [holder], []);

        AssertTypes([element, embedded, holder], plan.StructMarshallingTypes);
        AssertTypes([element, embedded], plan.UninitializedObjectTypes);
        Assert.Contains(CliTypeIdentity.SzArray(element), plan.AllocatedTypes);
        Assert.Contains(element, plan.AllocatedTypes);
        Assert.Contains(CliTypeIdentity.SzArray(element), plan.RuntimeTypes);
        Assert.Contains(CliTypeIdentity.SzArray(shade), plan.AllocatedTypes);
        Assert.DoesNotContain(shade, plan.StructMarshallingTypes);
    }

    // PtrToStructure's constructors are rooted only where the program both marshals structures and creates them by
    // their runtime type.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void StructureConstructorsAreRootedWhereStructuresAreCreatedByType(bool marshal, bool construct, bool rooted)
    {
        var fixture = new Fixture();
        var value = fixture.Type("Value", isValue: true);
        var demands = new List<MethodInstanceModel>();
        if (marshal) demands.Add(fixture.Method(RuntimeIntrinsic.StructMarshallingData));
        if (construct) demands.Add(fixture.Method(RuntimeIntrinsic.StructMarshallingConstruct));

        var plan = fixture.CreatePlanner().Plan(demands, [], [value], []);
        // A plan grown by a new seed under the same demands says the same.
        var planner = ThroughContract(fixture.CreatePlanner());
        var known = new RuntimeIntrinsicTypeRoots();
        _ = planner.Plan(demands, [], [value], [], known);
        var grown = planner.Plan([], [], [value, fixture.Type("Other", isValue: true)], [], known);

        Assert.Equal(rooted, plan.StructMarshallingConstructors);
        Assert.Equal(rooted, grown.StructMarshallingConstructors);
    }

    [Fact]
    public void ArrayReadsRetainBoxesForReachableRectangularValueElements()
    {
        var fixture = new Fixture();
        var integerType = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var stringType = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

        var plan = fixture.CreatePlanner().Plan([fixture.Method(RuntimeIntrinsic.ArrayGetValue)],
            [CliTypeIdentity.Array(integerType, 2), CliTypeIdentity.Array(stringType, 3)]);

        AssertTypes([integerType], plan.RuntimeTypes);
        AssertTypes([integerType], plan.AllocatedTypes);
    }

    [Fact]
    public void GenericNamedEnumValuesAndNullableInspectionCombineIndependentDemands()
    {
        var fixture = new Fixture();
        var enumType = fixture.Enum("State");
        var underlying = CliTypeIdentity.FromStackKind(CliValueKind.I8);
        var nullable = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"),
                "System", "Nullable`1", isValueType: true), [underlying]);

        var plan = fixture.CreatePlanner().Plan(
            [fixture.Method(RuntimeIntrinsic.EnumGetValues, [enumType]),
             fixture.Method(RuntimeIntrinsic.NullableGetUnderlyingType)],
            [enumType, nullable]);

        var array = CliTypeIdentity.SzArray(enumType);
        AssertTypes([enumType, array, underlying], plan.RuntimeTypes);
        Assert.Equal(array, Assert.Single(plan.AllocatedTypes));
    }

    [Fact]
    public void MetadataOnlyEnumOperationsAndArrayReadsDoNotInventEnumArrays()
    {
        var fixture = new Fixture();

        var plan = fixture.CreatePlanner().Plan(
            [fixture.Method(RuntimeIntrinsic.EnumGetName), fixture.Method(RuntimeIntrinsic.ArrayGetValue)],
            [fixture.Enum("State")]);

        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty, plan);
        Assert.Empty(fixture.DefinitionRequests);
    }

    [Fact]
    public void NullableArrayReadsRetainUnderlyingBoxesInsteadOfNullableBoxes()
    {
        var fixture = new Fixture();
        var underlying = fixture.Enum("Payload");
        var nullable = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "Nullable`1", true), [underlying]);
        var plan = fixture.CreatePlanner().Plan([fixture.Method(RuntimeIntrinsic.ArrayGetValue)],
            [nullable, CliTypeIdentity.SzArray(nullable)]);
        Assert.Equal(underlying, Assert.Single(plan.RuntimeTypes));
        Assert.Equal(underlying, Assert.Single(plan.AllocatedTypes));
    }

    [Fact]
    public void ArrayReadsRetainBoxesForReachableValueElementArraysOnly()
    {
        var fixture = new Fixture();
        var enumType = fixture.Enum("State");
        var integerType = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var stringType = CliTypeIdentity.Primitive(
            "string", CliValueKind.ManagedReference, isValueType: false);
        var enumArray = CliTypeIdentity.SzArray(enumType);
        var integerArray = CliTypeIdentity.SzArray(integerType);
        var stringArray = CliTypeIdentity.SzArray(stringType);

        var plan = fixture.CreatePlanner().Plan(
            [fixture.Method(RuntimeIntrinsic.ArrayGetValue)],
            [enumType, enumArray, integerArray, stringArray]);

        AssertTypes([enumType, integerType], plan.RuntimeTypes);
        AssertTypes([enumType, integerType], plan.AllocatedTypes);
        Assert.DoesNotContain(enumArray, plan.RuntimeTypes);
        Assert.DoesNotContain(integerArray, plan.RuntimeTypes);
        Assert.DoesNotContain(stringType, plan.AllocatedTypes);
        Assert.Empty(fixture.DefinitionRequests);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EnumNamesRetainTheStringArrayWithoutBoxingReferenceElements(bool generic, bool readElements)
    {
        var fixture = new Fixture();
        var enumType = fixture.Enum("State");
        var methods = new List<MethodInstanceModel>
        {
            fixture.Method(RuntimeIntrinsic.EnumGetNames, generic ? [enumType] : []),
        };
        if (readElements)
        {
            methods.Add(fixture.Method(RuntimeIntrinsic.ArrayGetValue));
        }

        var plan = fixture.CreatePlanner().Plan(methods, [enumType]);

        var element = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
        var array = CliTypeIdentity.SzArray(element);
        AssertTypes([element, array], plan.RuntimeTypes);
        Assert.Equal(array, Assert.Single(plan.AllocatedTypes));
        Assert.Empty(fixture.DefinitionRequests);
    }

    [Fact]
    public void TypeBasedValuesIgnoreNonEnumsAndOpenConstructedTypes()
    {
        var fixture = new Fixture();
        var nonEnum = fixture.Enum("OrdinaryValue");
        fixture.Definitions[nonEnum] = fixture.Definitions[nonEnum] with { IsEnum = false };
        var definition = fixture.Enum("Outer`1+Code", genericArity: 1);
        var open = fixture.Close(definition, CliTypeIdentity.GenericParameter(method: false, 0));
        var primitive = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var reference = CliTypeIdentity.Named(Fixture.Assembly, "Fixtures", "Reference", isValueType: false);

        var plan = fixture.CreatePlanner().Plan([fixture.Method(RuntimeIntrinsic.EnumGetValues)],
            [nonEnum, open, primitive, reference, CliTypeIdentity.SzArray(nonEnum)]);

        Assert.Empty(plan.RuntimeTypes);
        Assert.Empty(plan.AllocatedTypes);
        Assert.Equal(nonEnum, Assert.Single(fixture.DefinitionRequests));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToObjectRetainsBoxedClosedEnumsWithoutArrayDemand(bool generic)
    {
        var fixture = new Fixture();
        var definition = fixture.Enum(generic ? "Outer`1+Code" : "Code", genericArity: generic ? 1 : 0);
        var enumType = generic
            ? fixture.Close(definition, CliTypeIdentity.FromStackKind(CliValueKind.I4))
            : definition;

        var plan = fixture.CreatePlanner().Plan([fixture.Method(RuntimeIntrinsic.EnumToObject)], [enumType]);

        Assert.Equal(enumType, Assert.Single(plan.RuntimeTypes));
        Assert.Equal(enumType, Assert.Single(plan.AllocatedTypes));
    }

    [Fact]
    public void ToObjectDoesNotAllocateOpenEnumDefinitions()
    {
        var fixture = new Fixture();
        var definition = fixture.Enum("Outer`1+Code", genericArity: 1);

        var plan = fixture.CreatePlanner().Plan([fixture.Method(RuntimeIntrinsic.EnumToObject)], [definition]);

        Assert.Empty(plan.RuntimeTypes);
        Assert.Empty(plan.AllocatedTypes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void GenericValuesRejectArgumentsWithoutClosedEnumStorage(int invalidShape)
    {
        var fixture = new Fixture();
        var enumType = fixture.Enum("State");
        ImmutableArray<CliTypeIdentity> arguments = invalidShape switch
        {
            0 => [enumType, enumType],
            1 => [CliTypeIdentity.FromStackKind(CliValueKind.I4)],
            _ => [fixture.Enum("Outer`1+Code", genericArity: 1)],
        };
        var method = fixture.Method(RuntimeIntrinsic.EnumGetValues, arguments);

        var exception = Assert.Throws<CompilerException>(() => fixture.CreatePlanner().Plan([method], []));

        Assert.Equal(DiagnosticCode.RuntimeContract, exception.Diagnostic.Code);
        Assert.Contains(method.CanonicalName, exception.Message, StringComparison.Ordinal);
    }

    // A plan grown across a closure's expansions adds only what its new types reach while the demands stay the same,
    // plans everything again when a new method adds a demand, and equals the plan made afresh each time.
    [Fact]
    public void AGrowingPlanAddsWhatItsNewTypesReachAndReplansOnANewDemand()
    {
        var fixture = new Fixture();
        var first = fixture.Enum("First");
        var second = fixture.Enum("Second");
        var underlying = fixture.Definitions[first].EnumUnderlyingType;
        var values = fixture.Method(RuntimeIntrinsic.EnumGetValues);
        var reads = fixture.Method(RuntimeIntrinsic.ArrayGetValue);
        var planner = ThroughContract(fixture.CreatePlanner());
        var known = new RuntimeIntrinsicTypeRoots();

        var initial = planner.Plan([values], [first], [], [], known);
        AssertSame(planner.Plan([values], [first]), initial);
        AssertSame(initial, known.Plan);

        var grown = planner.Plan([], [first, second], [], [], known);
        AssertTypes([second, CliTypeIdentity.SzArray(second)], grown.RuntimeTypes);
        AssertTypes([CliTypeIdentity.SzArray(second)], grown.AllocatedTypes);
        AssertSame(planner.Plan([values], [first, second]), known.Plan);

        var demanded = planner.Plan([reads], [second], [], [], known);
        var fresh = planner.Plan([values, reads], [first, second]);
        AssertSame(fresh, demanded);
        AssertSame(fresh, known.Plan);
        Assert.Contains(underlying, demanded.AllocatedTypes);
    }

    private static void AssertSame(RuntimeIntrinsicTypeRootPlan expected, RuntimeIntrinsicTypeRootPlan actual)
    {
        Assert.Equal(expected.RuntimeTypes, actual.RuntimeTypes);
        Assert.Equal(expected.AllocatedTypes, actual.AllocatedTypes);
        Assert.Equal(expected.InitializedTypes, actual.InitializedTypes);
        Assert.Equal(expected.UninitializedObjectTypes, actual.UninitializedObjectTypes);
        Assert.Equal(expected.StructMarshallingTypes, actual.StructMarshallingTypes);
        Assert.Equal(expected.StructMarshallingFieldNames, actual.StructMarshallingFieldNames);
        Assert.Equal(expected.StructMarshallingConstructors, actual.StructMarshallingConstructors);
    }

    private sealed class Closure(StructureMarshallingReach reach) : IStructureMarshallingClosure
    {
        public StructureMarshallingReach Reach(IEnumerable<CliTypeIdentity> types) => reach;
    }

    // The shared shapes over a fixture element standing in for CoreLib's SharedArrayElement.
    private sealed class Shapes : ISharedArrayShapeResolver
    {
        private static readonly CliTypeIdentity Element =
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "SharedArrayElement", isValueType: false);

        internal static CliTypeIdentity Vector => CliTypeIdentity.SzArray(Element);

        internal static CliTypeIdentity Ranked(int rank) => CliTypeIdentity.Array(Element, rank);

        public CliTypeIdentity Resolve(int rank) => rank == 0 ? Vector : Ranked(rank);
    }

    [Fact]
    public void PlannerValidatesItsActorContract()
    {
        var fixture = new Fixture();
        var nullableTypes = new NullableTypeResolver();
        var closure = new Closure(Fixture.NoReach);
        var facts = new Shapes();
        Assert.Throws<ArgumentNullException>(() => new RuntimeIntrinsicTypeRootPlanner(null!, nullableTypes, fixture, new ArrayCreationRootPlanner(fixture), closure, facts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeIntrinsicTypeRootPlanner(fixture, null!, fixture, new ArrayCreationRootPlanner(fixture), closure, facts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeIntrinsicTypeRootPlanner(fixture, nullableTypes, null!, new ArrayCreationRootPlanner(fixture), closure, facts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeIntrinsicTypeRootPlanner(fixture, nullableTypes, fixture, null!, closure, facts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeIntrinsicTypeRootPlanner(fixture, nullableTypes, fixture, new ArrayCreationRootPlanner(fixture), null!, facts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeIntrinsicTypeRootPlanner(fixture, nullableTypes, fixture, new ArrayCreationRootPlanner(fixture), closure, null!));
        var planner = fixture.CreatePlanner();
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, []));
        Assert.Throws<ArgumentNullException>(() => planner.Plan([], null!));
    }

    private static void AssertTypes(IEnumerable<CliTypeIdentity> expected, ImmutableArray<CliTypeIdentity> actual) =>
        Assert.Equal(expected.OrderBy(type => type.CanonicalName, StringComparer.Ordinal), actual);

    private static IRuntimeIntrinsicTypeRootPlanner ThroughContract(IRuntimeIntrinsicTypeRootPlanner planner) => planner;

    private sealed class Fixture : IRuntimeIntrinsicRegistry, ITypeDefinitionResolver
    {
        internal static readonly AssemblyIdentity Assembly = new("in-memory");
        private readonly Dictionary<EntityKey, RuntimeIntrinsic> _intrinsics = [];
        private int _nextMethod;
        internal Dictionary<CliTypeIdentity, TypeDefinitionModel> Definitions { get; } = [];
        internal List<CliTypeIdentity> DefinitionRequests { get; } = [];

        internal static readonly StructureMarshallingReach NoReach = new([], [], []);

        internal IRuntimeIntrinsicTypeRootPlanner CreatePlanner(StructureMarshallingReach? reach = null) =>
            ThroughContract(new RuntimeIntrinsicTypeRootPlanner(this, new NullableTypeResolver(), this, new ArrayCreationRootPlanner(this),
                new Closure(reach ?? NoReach), new Shapes()));

        internal CliTypeIdentity Enum(string name, int genericArity = 0)
        {
            var definition = new TypeDefinitionModel(new(Assembly, 0x02000001 + Definitions.Count),
                "Fixtures", name, true, [], [])
            {
                IsEnum = true,
                GenericArity = genericArity,
                EnumUnderlyingType = CliTypeIdentity.Primitive("u2", CliValueKind.I4),
            };
            var identity = CliTypeIdentity.FromDefinition(definition);
            Definitions.Add(identity, definition);
            return identity;
        }

        internal CliTypeIdentity Type(string name, bool isValue = false, bool isAbstract = false,
            bool isInterface = false, bool byRefLike = false, int genericArity = 0,
            CliTypeLayoutKind layout = CliTypeLayoutKind.Auto)
        {
            var definition = new TypeDefinitionModel(new(Assembly, 0x02000001 + Definitions.Count),
                "Fixtures", name, isValue, [], [])
            {
                IsAbstract = isAbstract || isInterface,
                IsInterface = isInterface,
                IsByRefLike = byRefLike,
                GenericArity = genericArity,
                LayoutKind = layout,
            };
            var identity = CliTypeIdentity.FromDefinition(definition);
            Definitions.Add(identity, definition);
            return identity;
        }

        internal CliTypeIdentity Close(CliTypeIdentity definition, CliTypeIdentity argument)
        {
            var identity = CliTypeIdentity.GenericInstantiation(definition, [argument]);
            Definitions.Add(identity, Definitions[definition]);
            return identity;
        }

        internal MethodInstanceModel Method(RuntimeIntrinsic? intrinsic,
            ImmutableArray<CliTypeIdentity> arguments = default, bool underlyingResult = false)
        {
            var definition = new MethodDefinitionModel(new(Assembly, 0x06000001 + _nextMethod++),
                new(Assembly, 0x020000ff), underlyingResult ? "InternalGetValuesAsUnderlyingType" : "InternalGetValues",
                true, MethodSignatureModel.Create(CliValueKind.ManagedReference), 1);
            if (intrinsic is { } value)
            {
                _intrinsics.Add(definition.Key, value);
            }
            return new(definition, CliTypeIdentity.Named(Assembly, "Fixtures", "Owner", isValueType: false),
                arguments.IsDefault ? [] : arguments, definition.Signature);
        }

        // A method of System.Type with these parameters.
        internal MethodInstanceModel TypeMethod(string name, params CliValueKind[] parameters)
        {
            var definition = new MethodDefinitionModel(new(Assembly, 0x06000001 + _nextMethod++),
                new(Assembly, 0x020000fe), name, false, MethodSignatureModel.Create(CliValueKind.ManagedReference, parameters), 0);
            return new(definition, CliTypeIdentity.Named(Assembly, "System", "Type", isValueType: false), [],
                definition.Signature);
        }

        public bool TryGetIntrinsic(EntityKey candidate, out RuntimeIntrinsic intrinsic) =>
            _intrinsics.TryGetValue(candidate, out intrinsic);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            DefinitionRequests.Add(identity);
            return Definitions[identity];
        }
    }
}
