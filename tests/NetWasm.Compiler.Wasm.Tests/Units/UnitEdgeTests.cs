// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// A member a fact may lack fingerprints as none, a named one by its name.
public sealed class UnitFingerprintMemberTests
{
    private static readonly MethodDefinitionModel Definition = new(new EntityKey(UnitActorFixture.Assembly, 0x06000001),
        new EntityKey(UnitActorFixture.Assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 0);

    private delegate void Adding(ref UnitFingerprintBuilder builder);

    // The builder is passed by reference: a copy would gather content the original never fingerprints.
    private static UnitFingerprint Of(Adding add)
    {
        var builder = new UnitFingerprintBuilder();
        add(ref builder);
        return builder.Finish();
    }

    [Fact]
    public void AMethodOrFieldFingerprintsAsItsNameOrNone()
    {
        var method = new MethodInstanceModel(Definition, UnitActorFixture.Program, [], Definition.Signature);
        var field = new FieldInstanceModel(new FieldDefinitionModel(new EntityKey(UnitActorFixture.Assembly, 0x04000001),
            new EntityKey(UnitActorFixture.Assembly, 0x02000001), "count", CliValueKind.I4, IsStatic: false),
            UnitActorFixture.Program, CliTypeIdentity.Primitive("i4", CliValueKind.I4));

        Assert.Equal(Of((ref builder) => builder.Add(method.CanonicalName)), Of((ref builder) => builder.Add(method)));
        Assert.Equal(Of((ref builder) => builder.Add(field.CanonicalName)), Of((ref builder) => builder.Add(field)));
        Assert.Equal(Of((ref builder) => builder.Add((string?)null)),
            Of((ref builder) => builder.Add((MethodInstanceModel?)null)));
        Assert.Equal(Of((ref builder) => builder.Add((string?)null)),
            Of((ref builder) => builder.Add((FieldInstanceModel?)null)));
        Assert.NotEqual(Of((ref builder) => builder.Add(method)), Of((ref builder) => builder.Add(field)));
        Assert.NotEqual(Of((ref builder) => builder.Add(method)),
            Of((ref builder) => builder.Add((MethodInstanceModel?)null)));
    }
}

// An exact type an instruction names is a type the unit depends on, as any other it names.
public sealed class UnitExactTypeTests
{
    private static readonly AssemblyIdentity Shapes = new("Shapes");
    private static readonly CliTypeIdentity Circle = CliTypeIdentity.Named(Shapes, "Shapes", "Circle", isValueType: false);

    private static CilInstruction Naming(CilOperand operand) => new(0, 1, CilOperation.Nop, operand);

    [Fact]
    public void AnExactTypesAssemblyIsOneTheUnitDependsOn()
    {
        var body = UnitActorFixture.Method(naming: new CilOperand.ExactType(Circle));
        var names = new HashSet<string>(StringComparer.Ordinal);

        UnitAssemblies.Collect(body, names);

        Assert.Contains("Shapes", names);
        Assert.True(UnitQueryArguments.Of(body).Types.TryGetValue(Circle.CanonicalName, out var circle));
        Assert.Same(Circle, circle);
    }

    // An exact type and a type identity of the same type are different operands.
    [Fact]
    public void AnExactTypeIsNotTheTypeIdentityOfTheSameType()
    {
        var exact = new UnitFingerprintBuilder();
        exact.Add(Naming(new CilOperand.ExactType(Circle)));
        var identity = new UnitFingerprintBuilder();
        identity.Add(Naming(new CilOperand.TypeIdentity(Circle)));

        Assert.NotEqual(exact.Finish(), identity.Finish());
    }

    // A query a method's identities cannot answer is asked with the program's.
    [Fact]
    public void ArgumentsBeforeTheProgramsFallBackToThem()
    {
        var method = UnitQueryArguments.Of(UnitActorFixture.Method());
        var program = new UnitQueryArguments(Lookups.Of(new Dictionary<string, CliTypeIdentity> { [Circle.CanonicalName] = Circle }),
            Lookups.Of(new Dictionary<string, FieldInstanceModel>()), Lookups.Of(new Dictionary<string, MethodInstanceModel>()));

        var both = method.Before(program);

        Assert.True(both.Types.TryGetValue(UnitActorFixture.Program.CanonicalName, out _));
        Assert.True(both.Types.TryGetValue(Circle.CanonicalName, out _));
        Assert.False(both.Types.TryGetValue("[Shapes]Shapes.Square", out _));
    }
}

// The fingerprint names each operand kind; its last kind ends its switch, so a kind added
// to the closed set fails here until the fingerprint names it.
public sealed class UnitFingerprintOperandTests
{
    // Every operand a method body can hold; a switch's table is the decoder's alone, since bodies hold no switch.
    [Fact]
    public void TheFingerprintNamesEveryOperandKind() =>
        Assert.Equal(
            ["ArrayInitializerData", "BranchTarget", "CallSite", "ConstantF4", "ConstantF8", "ConstantI4", "ConstantI8", "Entity",
                "ExactType", "FieldInstance", "Index", "MethodInstance", "NeverRuns", "None", "NumericConversion", "ReadOnlySpanData",
                "TypeIdentity", "UserString", "VectorBytes"],
            typeof(CilOperand).GetNestedTypes().Where(type => type.IsSubclassOf(typeof(CilOperand)) && !type.IsAbstract &&
                    type != typeof(CilOperand.SwitchTargets))
                .Select(type => type.Name).Order(StringComparer.Ordinal));
}

// Unit types read back as written, an assembly without a name included; bytes cut short of
// a primitive's kinds are refused.
public sealed class UnitModelEdgeTests
{
    [Fact]
    public void ATypeOfAnUnnamedAssemblyReadsBack()
    {
        // A name no other test gives a type, so it is this one's own.
        var type = CliTypeIdentity.Named(default, "Shapes", "OfNoAssembly", isValueType: false);
        var writer = new UnitModelWriter();
        writer.Type(type);

        Assert.Same(type, new UnitModelReader(writer.ToArray(), new NoMethods(), new NoFields()).Type());
    }

    [Fact]
    public void APrimitiveCutShortOfItsStackKindIsRefused()
    {
        var writer = new UnitModelWriter();
        writer.Type(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
        var bytes = writer.ToArray();

        Assert.Throws<InvalidDataException>(() => new UnitModelReader(bytes.AsSpan(..^5).ToArray(), new NoMethods(), new NoFields()).Type());
    }

    internal sealed class NoMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }

    internal sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
    }
}

// A site's caller is usually its key's and is then not written; one that differs is. Bytes
// that name a text the key does not hold, or none, are refused; a root map keeps its
// anchors' types.
public sealed class UnitAnswerTextTests
{
    private const string Key = "Program::Run@00000004";
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Shape", isValueType: false);

    private static object RoundTrip(UnitQueryKind kind, string key, object value, IMethodRepository? methods = null) =>
        UnitAnswerCodec.Decode(kind, key, WholeUnitAnswers.Encode(kind, key, value)!, methods ?? new UnitModelEdgeTests.NoMethods(),
            new UnitModelEdgeTests.NoFields());

    [Theory]
    [InlineData("Program::Run")]
    [InlineData("Program::Other")]
    public void ASitesCallerReadsBackWhetherOrNotItIsItsKeys(string caller)
    {
        var site = new TypeTestSiteModel(caller, 4, Shape, [Shape]);

        var read = (UnitLookup<TypeTestSiteModel>)RoundTrip(UnitQueryKind.TypeTestSite, Key,
            new UnitLookup<TypeTestSiteModel>(true, site));

        Assert.Equal(caller, read.Value!.Caller);
    }

    // A run ends with a type's number or with its last subtype's.
    [Fact]
    public void ATypeTestsRunsReadBackWithTheirKindsOfNumbers()
    {
        var runs = new TypeTestRuns([new(Numbers.Type(4), Numbers.Type(4), true), new(Numbers.Type(6), Numbers.LastSubtype(9), false)], [Numbers.Type(12)]);

        var read = (UnitLookup<TypeTestRuns>)RoundTrip(UnitQueryKind.TypeTestRuns, "Shape", new UnitLookup<TypeTestRuns>(true, runs));

        Assert.True(read.Found);
        Assert.Equal(runs.Matching, read.Value!.Matching);
        Assert.Equal(runs.Shared, read.Value.Shared);
        Assert.False(((UnitLookup<TypeTestRuns>)RoundTrip(UnitQueryKind.TypeTestRuns, "Shape", new UnitLookup<TypeTestRuns>(false, null))).Found);
    }

    [Theory]
    [InlineData(nameof(UnitQueryKind.StructEquality))]
    [InlineData(nameof(UnitQueryKind.StructHashCode))]
    public void AStructsComparedFieldsReadBackWithTheMethodsTheyAsk(string kind)
    {
        var method = UnitActorFixture.Method().Method;
        ImmutableArray<ValueTypeEqualityField> fields = [new(4, Shape), new(8, Shape) { Method = method }];

        var read = (ImmutableArray<ValueTypeEqualityField>)RoundTrip(Enum.Parse<UnitQueryKind>(kind), "Shape", fields,
            new UnitAnswerCodecEdgeTests.OneMethod(method.Definition));

        Assert.Equal(fields.Select(Text), read.Select(Text));

        static (int, string, string?) Text(ValueTypeEqualityField field) => (field.Offset, field.Type.CanonicalName, field.Method?.CanonicalName);
    }

    // A site's answer carries where the tail many sites share starts (its targets or matching types,
    // issue 229); a site not found, another kind, or bytes too short to hold the offset have none.
    [Fact]
    public void ASitesAnswerCarriesWhereItsSharedTailStarts()
    {
        var method = UnitActorFixture.Method().Method;
        var dispatch = WholeUnitAnswers.Encode(UnitQueryKind.DispatchCallSite, Key, new UnitLookup<DispatchCallSiteModel>(
            true, new("Program::Run", 4, method, [new(Shape, method), new(Shape, method)])))!;
        var typeTest = WholeUnitAnswers.Encode(UnitQueryKind.TypeTestSite, Key,
            new UnitLookup<TypeTestSiteModel>(true, new("Program::Run", 4, Shape, [Shape, Shape])))!;

        Assert.Equal(2, System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(
            dispatch.AsSpan(UnitAnswerCodec.TailStart(UnitQueryKind.DispatchCallSite, dispatch))));
        Assert.Equal(2, System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(
            typeTest.AsSpan(UnitAnswerCodec.TailStart(UnitQueryKind.TypeTestSite, typeTest))));
        Assert.Equal(0, UnitAnswerCodec.TailStart(UnitQueryKind.TypeTestSite, WholeUnitAnswers.Encode(
            UnitQueryKind.TypeTestSite, Key, new UnitLookup<TypeTestSiteModel>(false, null))!));
        Assert.Equal(0, UnitAnswerCodec.TailStart(UnitQueryKind.StringTypeId,
            WholeUnitAnswers.Encode(UnitQueryKind.StringTypeId, "", Numbers.Type(7))!));
        Assert.Equal(0, UnitAnswerCodec.TailStart(UnitQueryKind.DispatchCallSite, [3]));
    }

    [Theory]
    [InlineData("usual")]
    [InlineData("missing")]
    public void ACallerTextTheBytesCannotNameIsRefused(string damage)
    {
        var format = WholeUnitAnswers.Encode(UnitQueryKind.StringTypeId, "", Numbers.Type(7))![0];
        var writer = new UnitModelWriter();
        writer.Byte(format);
        writer.Int(0);
        writer.Bool(true);
        // The caller is its key's, but the key names none; or it is not, but no text follows.
        writer.Bool(damage == "usual");
        if (damage == "missing") writer.String(null);
        writer.Int(4);
        writer.Type(Shape);
        writer.Types([Shape]);

        Assert.Throws<InvalidDataException>(() => UnitAnswerCodec.Decode(UnitQueryKind.TypeTestSite,
            damage == "usual" ? "no caller" : Key, writer.ToArray(), new UnitModelEdgeTests.NoMethods(), new UnitModelEdgeTests.NoFields()));
    }

    [Fact]
    public void ARootMapAnswerKeepsItsAnchorsTypes()
    {
        var method = UnitActorFixture.Method();
        var map = UnitActorFixture.RootMap(method, anchor: UnitActorFixture.Point);

        var read = (UnitLookup<MethodRootMap>)RoundTrip(UnitQueryKind.RootMap, "key", new UnitLookup<MethodRootMap>(true, map));

        Assert.Equal(map.AnchorPlan.Anchors, read.Value!.AnchorPlan.Anchors);
    }

    [Fact]
    public void ARootMapAnswerWhoseAnchorTypeIsNotKeptIsRefused()
    {
        var method = UnitActorFixture.Method();
        var map = UnitActorFixture.RootMap(method, anchor: UnitActorFixture.Point);
        var format = WholeUnitAnswers.Encode(UnitQueryKind.StringTypeId, "", Numbers.Type(7))![0];
        var writer = new UnitModelWriter();
        writer.Byte(format);
        writer.Bool(true);
        writer.Entity(map.Method);
        writer.Bytes(UnitRootMapWriter.Write(map).AsSpan());
        writer.Int(0);

        Assert.Throws<InvalidDataException>(() => UnitAnswerCodec.Decode(UnitQueryKind.RootMap, "key", writer.ToArray(),
            new UnitModelEdgeTests.NoMethods(), new UnitModelEdgeTests.NoFields()));
    }
}

// The last compile's answers replay only as they were kept: of the asked type, and kept.
public sealed class UnitAnswersReplayTests
{
    private static UnitAnswers Answers(ProgramNumber? value) => UnitAnswers.Over(UnitActorFixture.Store(new CompiledUnit("Program::Run",
        new(1, 1), [new(UnitQueryKind.StringTypeId, "", GivenAnswer.Of(5, 6, value is { } number ? [number] : [])) { Value = value }], [0x00, 0x0B], [], 1)
    { FunctionName = "f" }),
        new UnitModelEdgeTests.NoMethods(), new UnitModelEdgeTests.NoFields());

    [Fact]
    public void AKeptAnswerReplaysAsItsType()
    {
        Assert.Equal(Numbers.Type(7), Answers(Numbers.Type(7)).Get<ProgramNumber>(UnitQueryKind.StringTypeId, ""));
        Assert.Contains("was kept as ProgramNumber, not String", Assert.Throws<UnitReplayMissException>(() =>
            Answers(Numbers.Type(7)).Get<string>(UnitQueryKind.StringTypeId, "")).Message, StringComparison.Ordinal);
    }

    // A question the last compile kept no answer to counts as one it did not ask; an answer laid over it counts.
    [Fact]
    public void HoldsOnlyWhatWasKept()
    {
        Assert.True(Answers(Numbers.Type(7)).Holds(UnitQueryKind.StringTypeId, ""));
        Assert.False(Answers(null).Holds(UnitQueryKind.StringTypeId, ""));
        Assert.False(Answers(Numbers.Type(7)).Holds(UnitQueryKind.StringLayout, "a"));
        Assert.True(Answers(Numbers.Type(7)).Overlaid(new Dictionary<(UnitQueryKind Kind, string Key), object> { [(UnitQueryKind.StringLayout, "a")] = 1 },
            new HashSet<string>(StringComparer.Ordinal)).Holds(UnitQueryKind.StringLayout, "a"));
    }

    [Fact]
    public void AnAnswerNotKeptCannotBeReplayed() =>
        Assert.Contains("kept no answer", Assert.Throws<UnitReplayMissException>(() =>
            Answers(null).Get<ProgramNumber>(UnitQueryKind.StringTypeId, "")).Message, StringComparison.Ordinal);
}

// The replayed and recording views of the target answer as their queries do.
public sealed class UnitTargetViewEdgeTests
{
    private static UnitAnswers Given(UnitQueryKind kind, string key, object value) =>
        UnitAnswers.Over(UnitStore.Empty, new UnitModelEdgeTests.NoMethods(), new UnitModelEdgeTests.NoFields())
            .Overlaid(new Dictionary<(UnitQueryKind Kind, string Key), object> { [(kind, key)] = value },
                new HashSet<string>(StringComparer.Ordinal));

    [Fact]
    public void AReplayedNumberIsTheKeptOne()
    {
        var type = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Point", isValueType: true);
        var definition = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey);
        var method = new MethodInstanceModel(definition, type, [], definition.Signature);

        Assert.Equal(Numbers.Type(4), new ReplayTypeLayoutProvider(Given(UnitQueryKind.TypeTypeId, "", Numbers.Type(4))).TypeTypeId);
        Assert.Equal(new(ProgramNumberKind.TypeTable, 5),
            new ReplayStaticDataLayout(Given(UnitQueryKind.TypeTable, "address", new ProgramNumber(ProgramNumberKind.TypeTable, 5))).TypeTableAddress);
        Assert.Equal(new(ProgramNumberKind.MethodDescriptor, 6), new ReplayMemberDescriptorLayout(Given(UnitQueryKind.MethodDescriptorAddress,
            method.CanonicalName, new ProgramNumber(ProgramNumberKind.MethodDescriptor, 6))).GetDescriptorAddress(method));
    }

    // Code that asks whether a type has objects, and code that takes it for granted, get one answer.
    [Fact]
    public void AnObjectsLayoutIsKnownWhicheverWayTheLastCompileAskedForIt()
    {
        var (type, layout) = (CliTypeIdentity.FromStackKind(CliValueKind.I4), new ObjectLayout(Numbers.Type(4), 16, []));
        var taken = new ReplayTypeLayoutProvider(Given(UnitQueryKind.ObjectLayout, type.CanonicalName, layout));
        var looked = new ReplayTypeLayoutProvider(Given(UnitQueryKind.ObjectLayoutLookup, type.CanonicalName, new UnitLookup<ObjectLayout>(true, layout)));
        var without = new ReplayTypeLayoutProvider(Given(UnitQueryKind.ObjectLayoutLookup, type.CanonicalName, default(UnitLookup<ObjectLayout>)));

        foreach (var layouts in new[] { taken, looked })
        {
            Assert.Equal((layout.TypeId, layout.Size), (layouts.GetObjectLayout(type).TypeId, layouts.GetObjectLayout(type).Size));
            Assert.True(layouts.GetObjectLayout(type, out var found));
            Assert.Equal((layout.TypeId, layout.Size), (found.TypeId, found.Size));
        }

        Assert.False(without.GetObjectLayout(type, out _));
        Assert.ThrowsAny<Exception>(() => without.GetObjectLayout(type));
    }

    [Fact]
    public void AReplayedSiteTheLastCompileDidNotFindIsNotThere()
    {
        var sites = new ReplayLookup<string, DispatchCallSiteModel>(Given(UnitQueryKind.DispatchCallSite, "M@00000004",
            new UnitLookup<DispatchCallSiteModel>(false, null)), UnitQueryKind.DispatchCallSite, static key => key);

        Assert.False(sites.TryGetValue("M@00000004", out var site));
        Assert.Null(site);
    }

    // A replayed guard calls its initializer's function in the last compile's module, the index its plans give, not
    // one a unit kept; a guard the plans have no function for cannot be replayed, and one not found is not there.
    [Fact]
    public void AReplayedGuardCallsTheLastCompilesInitializerFunction()
    {
        StaticInitializerGuard recorded = new(2048, null, "Lazy::.cctor") { FunctionIndex = OptionalFunctionIndex.At(83) };
        var found = Lookups.Of<string, StaticInitializerGuard>(new Dictionary<string, StaticInitializerGuard>
        {
            ["Lib:0x06000001"] = recorded,
            ["Lib:0x06000002"] = recorded,
        });
        var guards = new ReplayStaticInitializerGuards(found, new([new("Lib:0x06000001", 94, 12, 2048)], new(4096, 95)));

        Assert.True(guards.TryGetValue("Lib:0x06000001", out var guard));
        Assert.Equal(recorded with { FunctionIndex = OptionalFunctionIndex.At(94) }, guard);
        Assert.False(guards.TryGetValue("Lib:0x06000003", out var absent));
        Assert.Null(absent);
        Assert.Contains("no initializer function for the guard 'Lib:0x06000002'", Assert.Throws<UnitReplayMissException>(
            () => guards.TryGetValue("Lib:0x06000002", out _)).Message, StringComparison.Ordinal);
        Assert.Throws<UnitReplayMissException>(() => new ReplayStaticInitializerGuards(found, null)
            .TryGetValue("Lib:0x06000001", out _));
    }

    // A guard's answer keeps where its state is and what it runs, not its function: that is the recording compile's.
    [Fact]
    public void AGuardsAnswerKeepsNoFunctionIndex()
    {
        StaticInitializerGuard guard = new(2048, null, "Lazy::.cctor") { FunctionIndex = OptionalFunctionIndex.At(83) };
        var bytes = WholeUnitAnswers.Encode(UnitQueryKind.StaticInitializerGuard, "Lib:0x06000001",
            new UnitLookup<StaticInitializerGuard>(true, guard))!;

        var decoded = (UnitLookup<StaticInitializerGuard>)UnitAnswerCodec.Decode(UnitQueryKind.StaticInitializerGuard,
            "Lib:0x06000001", bytes, new UnitModelEdgeTests.NoMethods(), new UnitModelEdgeTests.NoFields());

        Assert.True(decoded.Found);
        Assert.Equal(guard with { FunctionIndex = OptionalFunctionIndex.Missing }, decoded.Value);
    }

    [Fact]
    public void AWholeReadAnswersAsItsQuery()
    {
        IReadOnlyList<int> answered = [1, 2];
        var replayed = new ReplayWholeRead<IReadOnlyList<int>>(
            Given(UnitQueryKind.StringTypeId, "", answered), UnitQueryKind.StringTypeId);
        var log = new UnitDependencyLog();
        log.Begin();
        var recorded = new RecordingWholeRead<IReadOnlyList<int>>(Lookups.Whole<IReadOnlyList<int>>([3, 4]), log,
            UnitQueryKind.StringTypeId, static _ => GivenAnswer.Of(9, 9));

        Assert.Same(answered, replayed.Read());
        Assert.Equal([3, 4], recorded.Read());
        var read = Assert.Single(log.End());
        Assert.Equal((UnitQueryKind.StringTypeId, GivenAnswer.Of(9, 9)), (read.Kind, read.Answer));
    }

    [Fact]
    public void TheManagedThrowFunctionIsTheResolversOwn() =>
        Assert.Equal(OptionalFunctionIndex.At(12),
            new RecordingFunctionIndexResolver(new Throwing(), new UnitDependencyLog()).ManagedThrowFunction);

    [Fact]
    public void ARecordingTypeLayoutProviderNeedsItsProviderAndRecorder()
    {
        Assert.Throws<ArgumentNullException>(() => new RecordingTypeLayoutProvider(null!, new UnitDependencyLog()));
        Assert.Throws<ArgumentNullException>(() => new RecordingTypeLayoutProvider(new NoLayouts(), null!));
    }

    // A manifest whose segment is gone finds none of its units.
    [Fact]
    public void AStoreInMemoryWithoutItsSegmentFindsNoUnits()
    {
        var memory = new UnitStoreMemory();
        new MemoryUnitStoreCommitter(memory).Commit("app", new([],
            UnitManifestFormat.Write([new(1, 1, 64, 0, [], [])], [new(UnitStoreFormat.HashOf("Program::Run"), 0, 64)], 2),
            new HashSet<int> { 1 }, ""));

        using var store = new MemoryUnitStoreLoader(memory).Load("app");

        Assert.Null(store.Find("Program::Run"));
    }

    private sealed class Throwing : IFunctionIndexResolver
    {
        public OptionalFunctionIndex ManagedThrowFunction => OptionalFunctionIndex.At(12);
        public int Resolve(EntityKey method) => throw new NotSupportedException();
        public int Resolve(string method) => throw new NotSupportedException();
        public int Resolve(MethodInstanceModel method) => throw new NotSupportedException();
        public ProgramNumber Resolve(FunctionAddress address) => throw new NotSupportedException();

        public int Resolve(InteropImportKey import) => throw new NotSupportedException();
    }

    private sealed class NoLayouts : ITypeLayoutProvider
    {
        public ObjectLayout GetObjectLayout(CliTypeIdentity type) => throw new NotSupportedException();
        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout) => throw new NotSupportedException();
        public ObjectLayout GetObjectLayout(EntityKey type) => throw new NotSupportedException();
        public ProgramNumber StringTypeId => throw new NotSupportedException();
        public ProgramNumber TypeTypeId => throw new NotSupportedException();
    }
}
