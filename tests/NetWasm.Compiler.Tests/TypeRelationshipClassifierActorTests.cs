// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class TypeRelationshipClassifierActorTests
{
    private static readonly AssemblyIdentity Assembly = new("Tests");
    private static readonly CliTypeIdentity ObjectType = Named("Object");
    private static readonly CliTypeIdentity StringType = Named("String");
    private static readonly CliTypeIdentity ValueType = Named("Value", true);

    [Fact]
    public void PointerArrayElementsCompareStructurallyWithoutResolvingPointerDefinitions()
    {
        var classifier = Create(new DefinitionResolver());
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var empty = CliTypeIdentity.FromStackKind(CliValueKind.Void);
        var first = CliTypeIdentity.SzArray(CliTypeIdentity.UnmanagedPointer(integer));
        var other = CliTypeIdentity.SzArray(CliTypeIdentity.UnmanagedPointer(empty));
        Assert.True(classifier.Classify(first, first).IsAssignmentCompatible);
        Assert.False(classifier.Classify(first, other).IsAssignmentCompatible);
        Assert.False(classifier.Classify(other, first).IsAssignmentCompatible);
        Assert.False(classifier.Classify(first, CliTypeIdentity.SzArray(integer)).IsAssignmentCompatible);
        Assert.False(classifier.Classify(CliTypeIdentity.SzArray(integer), first).IsAssignmentCompatible);
    }

    [Fact]
    public void VectorToRankOneArrayPreservesExactValueElementCompatibility()
    {
        var classifier = Create(new DefinitionResolver());
        var element = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var vector = CliTypeIdentity.SzArray(element);
        var rankOne = CliTypeIdentity.Array(element, 1);

        Assert.True(classifier.Classify(vector, rankOne).IsAssignmentCompatible);
        Assert.False(classifier.Classify(rankOne, vector).IsAssignmentCompatible);
        Assert.False(classifier.Classify(vector, CliTypeIdentity.Array(element, 2)).IsAssignmentCompatible);
    }

    [Fact]
    public void ElementModifiersAndFunctionPointersDoNotResolveAsNamedDefinitions()
    {
        var classifier = Create(new DefinitionResolver());
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var longer = CliTypeIdentity.FromStackKind(CliValueKind.I8);
        var pointer = CliTypeIdentity.UnmanagedPointer(integer);
        var byref = CliTypeIdentity.ManagedByReference(integer);
        var otherByref = CliTypeIdentity.ManagedByReference(longer);
        var function = CliTypeIdentity.FunctionPointer(new(0, 0, 0, MethodSignatureModel.Create(CliValueKind.I4)));
        var otherFunction = CliTypeIdentity.FunctionPointer(new(0, 0, 0, MethodSignatureModel.Create(CliValueKind.I8)));
        foreach (var pair in new[] { (pointer, byref), (byref, pointer), (byref, otherByref),
            (function, otherFunction), (function, integer), (integer, function) })
            Assert.False(classifier.Classify(CliTypeIdentity.SzArray(pair.Item1),
                CliTypeIdentity.SzArray(pair.Item2)).IsAssignmentCompatible);
        Assert.True(classifier.Classify(CliTypeIdentity.SzArray(function),
            CliTypeIdentity.SzArray(function)).IsAssignmentCompatible);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnconstrainedGenericArrayElementsDoNotEstablishReferenceCovariance(bool methodParameter)
    {
        var classifier = Create(new DefinitionResolver(Definition(ObjectType, 1)));
        var candidate = CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(methodParameter, 0));
        var target = CliTypeIdentity.SzArray(ObjectType);

        Assert.False(classifier.Classify(candidate, target).IsAssignmentCompatible);
        Assert.False(classifier.Classify(target, candidate).IsAssignmentCompatible);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentColdQueriesPreserveRelationshipAndInterfaceResults(bool sameTarget)
    {
        var candidate = Named("Candidate");
        var target = Named("ITarget");
        var unrelated = Named("IUnrelated");
        using var overlap = new Barrier(2);
        var classifier = new TypeRelationshipClassifier(
            new ArrayTypeFinder(),
            new DefinitionResolver(Definition(candidate, 1), Definition(target, 2),
                Definition(unrelated, 3)),
            new ArrayTypeIdentityResolver(),
            new OverlappingInterfaceResolver(candidate, target, overlap),
            new BaseResolver(),
            new ReducedArrayElementResolver(new DefinitionResolver()));
        var secondTarget = sameTarget ? target : unrelated;

        var first = Task.Factory.StartNew(
            () => ((ITypeRelationshipClassifier)classifier).Classify(candidate, target),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var second = Task.Factory.StartNew(
            () => ((ITypeRelationshipClassifier)classifier).Classify(candidate, secondTarget),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var results = await Task.WhenAll(first, second);

        Assert.True(results[0].IsAssignmentCompatible);
        Assert.Equal(sameTarget, results[1].IsAssignmentCompatible);
        Assert.Equal(results[0], ((ITypeRelationshipClassifier)classifier).Classify(candidate, target));
        Assert.Equal(results[1], ((ITypeRelationshipClassifier)classifier).Classify(candidate, secondTarget));
    }

    private sealed class OverlappingInterfaceResolver(
        CliTypeIdentity candidate, CliTypeIdentity target, Barrier overlap) : IImplementedInterfaceResolver
    {
        private int _calls;

        public ImmutableArray<CliTypeIdentity> GetInterfaces(CliTypeIdentity type)
        {
            if (!type.Equals(candidate)) return [];
            if (Interlocked.Increment(ref _calls) <= 2 &&
                !overlap.SignalAndWait(TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException("Concurrent requests did not overlap.");
            }
            return [target];
        }
    }

    [Fact]
    public void GenericVarianceRequiresCompatibleReferenceTypeArguments()
    {
        var covariant = Generic("IOutput`1");
        var contravariant = Generic("IInput`1");
        var invariant = Generic("IInvariant`1");
        var malformed = Generic("IMalformed`1");
        var mixed = Generic("IMixed`2");
        var covariantDelegate = Generic("Producer`1");
        var definitions = new DefinitionResolver(
            Definition(ObjectType, 1),
            Definition(StringType, 2),
            Definition(ValueType, 3),
            Definition(covariant, 10, CliGenericVariance.Covariant),
            Definition(contravariant, 11, CliGenericVariance.Contravariant),
            Definition(invariant, 12, CliGenericVariance.Invariant),
            Definition(malformed, 13),
            Definition(mixed, 14, CliGenericVariance.Invariant, CliGenericVariance.Covariant),
            Definition(covariantDelegate, 15, CliGenericVariance.Covariant));
        var classifier = Create(definitions, new BaseResolver(
            (StringType, ObjectType)));

        Assert.True(classifier.Classify(
            Instantiate(covariant, StringType),
            Instantiate(covariant, ObjectType)).RequiresVariantMethodResolution);
        Assert.True(classifier.Classify(
            Instantiate(contravariant, ObjectType),
            Instantiate(contravariant, StringType)).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            Instantiate(covariant, StringType),
            Instantiate(covariant, StringType)).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            Instantiate(covariant, ValueType),
            Instantiate(covariant, ObjectType)).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            Instantiate(covariant, ObjectType),
            Instantiate(covariant, ValueType)).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            Instantiate(invariant, StringType),
            Instantiate(invariant, ObjectType)).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            Instantiate(contravariant, StringType),
            Instantiate(contravariant, ObjectType)).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            Instantiate(malformed, StringType),
            Instantiate(malformed, ObjectType)).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            Instantiate(covariant, StringType),
            ObjectType).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            ObjectType,
            Instantiate(covariant, StringType)).RequiresVariantMethodResolution);
        Assert.False(classifier.Classify(
            CliTypeIdentity.GenericInstantiation(
                covariant,
                [StringType, ObjectType]),
            Instantiate(covariant, StringType)).RequiresVariantMethodResolution);
        Assert.True(classifier.Classify(
            CliTypeIdentity.GenericInstantiation(mixed, [StringType, StringType]),
            CliTypeIdentity.GenericInstantiation(mixed, [StringType, ObjectType])).RequiresVariantMethodResolution);
        Assert.True(classifier.Classify(
            Instantiate(covariantDelegate, StringType),
            Instantiate(covariantDelegate, ObjectType)).IsAssignmentCompatible);
        Assert.True(classifier.Classify(
            Instantiate(covariant, Instantiate(covariant, StringType)),
            Instantiate(covariant, Instantiate(covariant, ObjectType))).IsAssignmentCompatible);
    }

    [Fact]
    public void VariantInstantiationsAreAssignableToTheirVariantTargets()
    {
        // The pair IEnumerator<string> to IEnumerator<object> is one assignable relationship that needs variant
        // method resolution, whether the candidate is the interface itself, a delegate, or a type implementing it.
        var output = Generic("IOutput`1");
        var producer = Generic("Producer`1");
        var candidate = Named("Candidate");
        var classifier = new TypeRelationshipClassifier(
            new ArrayTypeFinder(),
            new DefinitionResolver(
                Definition(ObjectType, 1),
                Definition(StringType, 2),
                Definition(candidate, 3),
                Definition(output, 4, CliGenericVariance.Covariant),
                Definition(producer, 5, CliGenericVariance.Covariant)),
            new ArrayTypeIdentityResolver(),
            new InterfaceResolver((candidate, Instantiate(output, StringType))),
            new BaseResolver((StringType, ObjectType)),
            new ReducedArrayElementResolver(new DefinitionResolver()));

        foreach (var (source, target) in new[]
        {
            (Instantiate(output, StringType), Instantiate(output, ObjectType)),
            (Instantiate(producer, StringType), Instantiate(producer, ObjectType)),
            (candidate, Instantiate(output, ObjectType)),
        })
        {
            var relationship = classifier.Classify(source, target);
            Assert.True(relationship.IsAssignmentCompatible);
            Assert.True(relationship.RequiresVariantMethodResolution);
        }
        Assert.False(classifier.Classify(Instantiate(output, ObjectType), Instantiate(output, StringType)).IsAssignmentCompatible);
        Assert.False(classifier.Classify(candidate, Instantiate(output, StringType)).RequiresVariantMethodResolution);
    }

    [Fact]
    public void ExactGenericInterfaceMatchUsesHierarchyWithoutVariantResolution()
    {
        var output = Generic("IOutput`1");
        var exact = Instantiate(output, StringType);
        var classifier = Create(new DefinitionResolver(
            Definition(ObjectType, 1),
            Definition(StringType, 2),
            Definition(output, 3, CliGenericVariance.Covariant)));

        var relationship = classifier.Classify(exact, exact);

        Assert.True(relationship.IsAssignmentCompatible);
        Assert.True(relationship.IsAssignmentCompatible);
        Assert.False(relationship.RequiresVariantMethodResolution);
    }

    [Fact]
    public void OpenGenericParametersAreComparedWithoutDefinitionResolution()
    {
        var invariant = Generic("IInvariant");
        var definitions = new DefinitionResolver(
            Definition(invariant, 1, CliGenericVariance.Invariant));
        var classifier = Create(definitions);
        var openType = Instantiate(
            invariant,
            CliTypeIdentity.GenericParameter(method: false, index: 0));
        var closedType = Instantiate(invariant, Named("Concrete"));

        Assert.False(classifier.Classify(openType, closedType).IsAssignmentCompatible);
        Assert.False(classifier.Classify(closedType, openType).IsAssignmentCompatible);
    }

    [Fact]
    public void ReferenceInterfacesAreAssignableToObjectThroughGenericVariance()
    {
        var systemObject = CliTypeIdentity.Named(
            Assembly,
            "System",
            "Object",
            isValueType: false);
        var serviceContract = Named("IServiceContract");
        var covariantDelegate = Generic("CovariantDelegate");
        var classifier = Create(
            new DefinitionResolver(
                new TypeDefinitionModel(
                    new EntityKey(Assembly, 1),
                    "System",
                    "Object",
                    false,
                    [],
                    []),
                Definition(serviceContract, 2),
                Definition(covariantDelegate, 3, CliGenericVariance.Covariant)),
            new BaseResolver());

        Assert.True(classifier.Classify(serviceContract, systemObject).IsAssignmentCompatible);
        Assert.True(classifier.Classify(
            Instantiate(covariantDelegate, serviceContract),
            Instantiate(covariantDelegate, systemObject)).IsAssignmentCompatible);
    }

    [Fact]
    public void ArrayRelationshipsApplyCliShapeElementAndInterfaceRules()
    {
        var arrayType = Named("Array");
        var interfaces = new[]
        {
            ArrayInterface("IEnumerable`1"),
            ArrayInterface("ICollection`1"),
            ArrayInterface("IList`1"),
            ArrayInterface("IReadOnlyCollection`1"),
            ArrayInterface("IReadOnlyList`1"),
        };
        var unrelatedInterface = ArrayInterface("IUnrelated`1");
        var definitions = new DefinitionResolver(
        [
            Definition(ObjectType, 1),
            Definition(StringType, 2),
            Definition(ValueType, 3),
            Definition(arrayType, 20),
            .. interfaces.Select((identity, index) =>
                ArrayInterfaceDefinition(identity, 21 + index)),
            ArrayInterfaceDefinition(unrelatedInterface, 30),
        ]);
        var classifier = new TypeRelationshipClassifier(
            new ArrayTypeFinder(),
            definitions,
            new ArrayTypeIdentityResolver(),
            new EmptyInterfaceResolver(),
            new BaseResolver((StringType, ObjectType)),
            new ReducedArrayElementResolver(definitions));
        var strings = CliTypeIdentity.SzArray(StringType);

        foreach (var interfaceType in interfaces)
        {
            var relationship = classifier.Classify(
                strings,
                Instantiate(interfaceType, StringType));
            Assert.True(relationship.IsAssignmentCompatible);
            Assert.True(relationship.IsSzArrayGenericInterface);
        }
        Assert.False(classifier.Classify(
            strings,
            Instantiate(unrelatedInterface, StringType)).IsSzArrayGenericInterface);
        Assert.True(classifier.Classify(
            strings,
            Instantiate(interfaces[0], ObjectType)).IsSzArrayGenericInterface);
        Assert.True(classifier.Classify(strings, CliTypeIdentity.SzArray(StringType)).IsAssignmentCompatible);
        Assert.True(classifier.Classify(strings, CliTypeIdentity.SzArray(ObjectType)).IsAssignmentCompatible);
        Assert.False(classifier.Classify(
            strings,
            CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(StringType))).IsAssignmentCompatible);
        Assert.False(classifier.Classify(StringType, CliTypeIdentity.SzArray(StringType)).IsAssignmentCompatible);
        Assert.True(classifier.Classify(
            CliTypeIdentity.Array(StringType, 2),
            CliTypeIdentity.Array(StringType, 2)).IsAssignmentCompatible);
        Assert.False(classifier.Classify(
            CliTypeIdentity.Array(StringType, 2),
            CliTypeIdentity.Array(StringType, 3)).IsAssignmentCompatible);
        Assert.True(classifier.Classify(
            strings,
            CliTypeIdentity.Array(StringType, 1)).IsAssignmentCompatible);
        Assert.False(classifier.Classify(
            CliTypeIdentity.Array(StringType, 1),
            strings).IsAssignmentCompatible);
        Assert.False(classifier.Classify(strings, ObjectType).IsAssignmentCompatible);
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        ArrayTypeFinder types = new();
        DefinitionResolver definitions = new();
        ArrayTypeIdentityResolver identities = new();
        EmptyInterfaceResolver interfaces = new();
        BaseResolver bases = new();
        ReducedArrayElementResolver reduced = new(definitions);
        Assert.Throws<ArgumentNullException>(() => new TypeRelationshipClassifier(null!, definitions, identities, interfaces, bases, reduced));
        Assert.Throws<ArgumentNullException>(() => new TypeRelationshipClassifier(types, null!, identities, interfaces, bases, reduced));
        Assert.Throws<ArgumentNullException>(() => new TypeRelationshipClassifier(types, definitions, null!, interfaces, bases, reduced));
        Assert.Throws<ArgumentNullException>(() => new TypeRelationshipClassifier(types, definitions, identities, null!, bases, reduced));
        Assert.Throws<ArgumentNullException>(() => new TypeRelationshipClassifier(types, definitions, identities, interfaces, null!, reduced));
        Assert.Throws<ArgumentNullException>(() => new TypeRelationshipClassifier(types, definitions, identities, interfaces, bases, null!));
    }

    [Fact]
    public void ArrayRelationshipsUseOnlyCliReducedIntegralElementPairs()
    {
        var classifier = Create(new DefinitionResolver(
            Definition(ObjectType, 1)));
        var i1 = CliTypeIdentity.Primitive("i1", CliValueKind.I4);
        var u1 = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
        var i2 = CliTypeIdentity.Primitive("i2", CliValueKind.I4);
        var u2 = CliTypeIdentity.Primitive("u2", CliValueKind.I4);
        var i4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var u4 = CliTypeIdentity.Primitive("u4", CliValueKind.I4);
        var i8 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
        var u8 = CliTypeIdentity.Primitive("u8", CliValueKind.I8);
        var nativeInt = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
        var nativeUInt = CliTypeIdentity.Primitive("nativeuint", CliValueKind.NativeInt);
        var enumType = Named("Number", true).WithStackStorageType(i4);

        Assert.True(IsArrayAssignable(classifier, i1, u1));
        Assert.True(IsArrayAssignable(classifier, i2, u2));
        Assert.True(IsArrayAssignable(classifier, i4, u4));
        Assert.True(IsArrayAssignable(classifier, i8, u8));
        Assert.True(IsArrayAssignable(classifier, nativeInt, nativeUInt));
        Assert.True(IsArrayAssignable(classifier, enumType, i4));
        Assert.False(IsArrayAssignable(
            classifier,
            CliTypeIdentity.Primitive("bool", CliValueKind.I4),
            u1));
        Assert.False(IsArrayAssignable(
            classifier,
            CliTypeIdentity.Primitive("char", CliValueKind.I4),
            u2));
        Assert.False(IsArrayAssignable(
            classifier,
            CliTypeIdentity.Primitive("f4", CliValueKind.F4),
            i4));
    }

    // An enum decoded from another assembly's reference carries no underlying type yet equals the one decoded from
    // its definition, so the classifier reads the enum's from its definition: its arrays convert to the arrays of
    // the other enums and integers of the same reduced type whichever of the two identities is classified first.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEnumArrayConvertsThroughItsDefinitionsUnderlyingType(bool referencedFirst)
    {
        var i4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var referenced = Named("State", true);
        var defined = referenced.WithStackStorageType(i4);
        var other = Named("Kind", true).WithStackStorageType(i4);
        var classifier = Create(new DefinitionResolver(
            Definition(ObjectType, 1),
            Definition(referenced, 2) with { IsEnum = true, EnumUnderlyingType = i4 },
            Definition(other, 3) with { IsEnum = true, EnumUnderlyingType = i4 },
            Definition(ValueType, 4)));
        var (first, second) = referencedFirst ? (referenced, defined) : (defined, referenced);

        Assert.True(IsArrayAssignable(classifier, first, other));
        Assert.True(IsArrayAssignable(classifier, second, other));
        Assert.True(IsArrayAssignable(classifier, other, referenced));
        Assert.True(IsArrayAssignable(classifier, referenced, i4));
        Assert.False(IsArrayAssignable(classifier, referenced, CliTypeIdentity.Primitive("i8", CliValueKind.I8)));
        Assert.False(IsArrayAssignable(classifier, ValueType, referenced));
    }

    private static bool IsArrayAssignable(
        TypeRelationshipClassifier classifier,
        CliTypeIdentity candidate,
        CliTypeIdentity target) => classifier.Classify(
            CliTypeIdentity.SzArray(candidate),
            CliTypeIdentity.SzArray(target)).IsAssignmentCompatible;

    [Fact]
    public void ReferenceArrayCovarianceRecursesAcrossJaggedAndRankedArrays()
    {
        var marker = Named("Marker");
        var markerInterface = Named("IMarker");
        var definitions = new DefinitionResolver(
            [
                Definition(ObjectType, 1),
                Definition(ValueType, 2),
                Definition(marker, 3),
                Definition(markerInterface, 4)
            ]);
#pragma warning disable CA1859 // Exercise the one-action capability contract directly.
        ITypeRelationshipClassifier classifier = new TypeRelationshipClassifier(
            new ArrayTypeFinder(),
            definitions,
            new ArrayTypeIdentityResolver(),
            new InterfaceResolver((marker, markerInterface)),
            new BaseResolver(),
            new ReducedArrayElementResolver(definitions));
#pragma warning restore CA1859

        var markerArray = CliTypeIdentity.SzArray(marker);
        var interfaceArray = CliTypeIdentity.SzArray(markerInterface);

        Assert.True(classifier.Classify(markerArray, interfaceArray).IsAssignmentCompatible);
        Assert.True(classifier.Classify(
            CliTypeIdentity.SzArray(markerArray),
            CliTypeIdentity.SzArray(interfaceArray)).IsAssignmentCompatible);
        Assert.True(classifier.Classify(
            CliTypeIdentity.Array(marker, 2),
            CliTypeIdentity.Array(markerInterface, 2)).IsAssignmentCompatible);
        Assert.False(classifier.Classify(interfaceArray, markerArray).IsAssignmentCompatible);
        Assert.False(classifier.Classify(
            CliTypeIdentity.Array(marker, 2),
            CliTypeIdentity.Array(markerInterface, 3)).IsAssignmentCompatible);
        Assert.False(classifier.Classify(
            CliTypeIdentity.SzArray(ValueType),
            CliTypeIdentity.SzArray(ObjectType)).IsAssignmentCompatible);
        Assert.False(classifier.Classify(
            CliTypeIdentity.SzArray(ObjectType),
            CliTypeIdentity.SzArray(ValueType)).IsAssignmentCompatible);
        var genericParameterArray = CliTypeIdentity.SzArray(
            CliTypeIdentity.GenericParameter(method: true, index: 0));
        Assert.True(classifier.Classify(genericParameterArray, genericParameterArray).IsAssignmentCompatible);
        // A shared array converts to no array whose element is still a generic parameter.
        var shared = CliTypeIdentity.SzArray(CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System",
            "SharedArrayElement", false));
        Assert.False(classifier.Classify(shared, genericParameterArray).IsAssignmentCompatible);
    }

    [Fact]
    public void InterfaceRelationshipsTraverseInheritanceAndTerminateCycles()
    {
        var target = Generic("ITarget`1");
        var missing = Generic("IMissing`1");
        var inherited = Instantiate(target, StringType);
        var missingInterface = Instantiate(missing, StringType);
        var candidate = Named("Candidate");
        var cycle = Named("Cycle");
        var cyclicCandidate = Named("CyclicCandidate");
        var definitions = new DefinitionResolver(
            Definition(ObjectType, 1),
            Definition(StringType, 2),
            Definition(candidate, 3),
            Definition(cycle, 4),
            Definition(target, 5, CliGenericVariance.Covariant),
            Definition(cyclicCandidate, 6),
            Definition(missing, 7, CliGenericVariance.Covariant));
        var classifier = new TypeRelationshipClassifier(
            new ArrayTypeFinder(),
            definitions,
            new ArrayTypeIdentityResolver(),
            new InterfaceResolver(
                (cycle, inherited),
                (cyclicCandidate, cycle),
                (cycle, cyclicCandidate)),
            new BaseResolver((candidate, cycle)),
            new ReducedArrayElementResolver(definitions));

        Assert.True(classifier.Classify(candidate, inherited).IsAssignmentCompatible);
        Assert.True(classifier.Classify(cyclicCandidate, inherited).IsAssignmentCompatible);
        Assert.False(classifier.Classify(
            cyclicCandidate,
            missingInterface).IsAssignmentCompatible);
    }

    [Fact]
    public void ImplementedInterfacesApplyVarianceBeforeRejectingUnrelatedTargets()
    {
        var output = Generic("IOutput`1");
        var candidate = Named("Candidate");
        var covariantString = Instantiate(output, StringType);
        var covariantObject = Instantiate(output, ObjectType);
        var unrelated = Instantiate(output, ValueType);
        var definitions = new DefinitionResolver(
            Definition(ObjectType, 1),
            Definition(StringType, 2),
            Definition(ValueType, 3),
            Definition(candidate, 4),
            Definition(output, 5, CliGenericVariance.Covariant));
        var classifier = new TypeRelationshipClassifier(
            new ArrayTypeFinder(),
            definitions,
            new ArrayTypeIdentityResolver(),
            new InterfaceResolver((candidate, covariantString)),
            new BaseResolver((StringType, ObjectType)),
            new ReducedArrayElementResolver(definitions));

        Assert.True(classifier.Classify(
            candidate,
            covariantObject).IsAssignmentCompatible);
        Assert.False(classifier.Classify(
            candidate,
            unrelated).IsAssignmentCompatible);
    }

    [Fact]
    public void RepeatedRelationshipReusesTheCanonicalPairResult()
    {
        var target = Named("ITarget");
        var unrelatedTarget = Named("IUnrelatedTarget");
        var candidate = Named("Candidate");
        var definitions = new DefinitionResolver(Definition(unrelatedTarget, 3),
            Definition(target, 1),
            Definition(candidate, 2));
        var interfaces = new CountingInterfaceResolver(candidate, target);
        var classifier = new TypeRelationshipClassifier(
            new ArrayTypeFinder(),
            definitions,
            new ArrayTypeIdentityResolver(),
            interfaces,
            new BaseResolver(),
            new ReducedArrayElementResolver(definitions));

        Assert.True(classifier.Classify(candidate, target).IsAssignmentCompatible);
        var callsAfterFirstClassification = interfaces.CallCount;
        Assert.True(classifier.Classify(candidate, target).IsAssignmentCompatible);

        Assert.Equal(2, callsAfterFirstClassification);
        Assert.Equal(callsAfterFirstClassification, interfaces.CallCount);
        Assert.False(classifier.Classify(candidate, unrelatedTarget).IsAssignmentCompatible);
        Assert.Equal(callsAfterFirstClassification, interfaces.CallCount);
    }

    private static TypeRelationshipClassifier Create(
        ITypeDefinitionResolver definitions,
        IBaseTypeResolver? bases = null) => new TypeRelationshipClassifier(
            new ArrayTypeFinder(),
            definitions,
            new ArrayTypeIdentityResolver(),
            new EmptyInterfaceResolver(),
            bases ?? new BaseResolver(),
            new ReducedArrayElementResolver(definitions));

    private static CliTypeIdentity Named(string name, bool value = false) =>
        CliTypeIdentity.Named(Assembly, "Tests", name, value);

    private static CliTypeIdentity Generic(string name) =>
        CliTypeIdentity.Named(Assembly, "Tests", name, false);

    private static CliTypeIdentity ArrayInterface(string name) =>
        CliTypeIdentity.Named(
            Assembly,
            "System.Collections.Generic",
            name,
            false);

    private static TypeDefinitionModel ArrayInterfaceDefinition(
        CliTypeIdentity identity,
        int token) => new(
            new EntityKey(Assembly, token),
            "System.Collections.Generic",
            identity.FullName!["System.Collections.Generic.".Length..],
            false,
            [],
            [])
        {
            IsInterface = true,
            GenericArity = 1,
            GenericParameterVariances = [CliGenericVariance.Invariant],
        };

    private static CliTypeIdentity Instantiate(
        CliTypeIdentity definition,
        CliTypeIdentity argument) =>
        CliTypeIdentity.GenericInstantiation(definition, [argument]);

    private static TypeDefinitionModel Definition(
        CliTypeIdentity identity,
        int token,
        params CliGenericVariance[] variances) => new(
            new EntityKey(Assembly, token),
            "Tests",
            identity.FullName!["Tests.".Length..],
            identity.IsValueType,
            [],
            [])
        {
            IsInterface = identity.FullName!["Tests.".Length..].StartsWith('I'),
            GenericArity = variances.Length == 0 &&
                identity.FullName!["Tests.".Length..].StartsWith('I') ? 1 :
                variances.Length,
            GenericParameterVariances = [.. variances],
        };

    private sealed class DefinitionResolver(params TypeDefinitionModel[] definitions) :
        ITypeDefinitionResolver
    {
        private readonly Dictionary<string, TypeDefinitionModel> _definitions =
            definitions.ToDictionary(definition => definition.FullName);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var fullName = identity.ElementType?.FullName ?? identity.FullName;
            if (fullName is null && identity.CanonicalName == "primitive:object")
            {
                fullName = "System.Object";
            }

            return _definitions[fullName ?? throw new InvalidOperationException(
                $"Test identity '{identity.CanonicalName}' has no metadata full name.")];
        }
    }

    private sealed class BaseResolver(
        params (CliTypeIdentity Type, CliTypeIdentity Base)[] bases) : IBaseTypeResolver
    {
        private readonly Dictionary<CliTypeIdentity, CliTypeIdentity> _bases =
            bases.ToDictionary(pair => pair.Type, pair => pair.Base);

        public CliTypeIdentity? Resolve(CliTypeIdentity type) =>
            _bases.GetValueOrDefault(type);
    }

    private sealed class EmptyInterfaceResolver : IImplementedInterfaceResolver
    {
        public ImmutableArray<CliTypeIdentity> GetInterfaces(CliTypeIdentity type) => [];
    }

    private sealed class InterfaceResolver(
        params (CliTypeIdentity Type, CliTypeIdentity Interface)[] mappings) :
        IImplementedInterfaceResolver
    {
        public ImmutableArray<CliTypeIdentity> GetInterfaces(CliTypeIdentity type) =>
            [.. mappings
                .Where(mapping => mapping.Type == type)
                .Select(mapping => mapping.Interface)];
    }

    private sealed class CountingInterfaceResolver(
        CliTypeIdentity candidate,
        CliTypeIdentity target) : IImplementedInterfaceResolver
    {
        public int CallCount { get; private set; }

        public ImmutableArray<CliTypeIdentity> GetInterfaces(CliTypeIdentity type)
        {
            CallCount++;
            return type.Equals(candidate) ? [target] : [];
        }
    }

    private sealed class ArrayTypeFinder : ITypeFinder
    {
        public TypeDefinitionModel FindType(string fullName, string feature) =>
            Definition(Named("Array"), 20);
    }

    private sealed class ArrayTypeIdentityResolver : ITypeIdentityResolver
    {
        public CliTypeIdentity GetTypeIdentity(EntityKey key) => Named("Array");
    }
}
