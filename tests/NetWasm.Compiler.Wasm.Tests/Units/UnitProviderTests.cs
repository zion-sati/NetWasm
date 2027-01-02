// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Collections;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// The providers a unit's emission asks through: recording ones record each answer under
// the key a replaying compile asks it by, and replaying ones answer from the last compile's
// answers, refusing what they cannot answer one key at a time.
public sealed class UnitProviderTests
{
    private static readonly CliTypeIdentity Point = CliTypeIdentity.Named(
        new AssemblyIdentity("Program"), "", "Point", isValueType: true);
    private static readonly ImmutableArray<ValueTypeDescriptorLayout> Values = [new(Point, 7, 16, 8, [])];
    private static readonly ImmutableArray<MetadataTypeDescriptorLayout> Metadata = [new(Point, 9)];
    private static readonly ImmutableArray<StructMarshallingLayout> Marshalled = [new(Point, 7, 160)];

    [Fact]
    public void WholeProgramDataIsRecordedOncePerMethodAndAnsweredUnchanged()
    {
        var log = new UnitDependencyLog();
        var data = new RecordingStaticDataLayout(new Data(), log);
        var descriptors = new RecordingTypeDescriptorSource(new Descriptors(), log);

        log.Begin();
        Assert.Equal(256, data.StaticDataEnd);
        Assert.Equal(192, data.StaticRootTableAddress);
        Assert.Equal(192, data.StaticRootTableAddress);
        Assert.Equal(1024, data.TypeObjectCacheAddress.Value);
        Assert.Equal(64, data.StringLiteralsStart.Value);
        Assert.Equal(96, data.StringLiteralsEnd.Value);
        Assert.Equal(Values, descriptors.ValueTypeDescriptors);
        Assert.Equal(Values, descriptors.ValueTypeDescriptors);
        Assert.Equal(Metadata, descriptors.MetadataTypeDescriptors);
        Assert.Equal(Metadata, descriptors.MetadataTypeDescriptors);
        var dependencies = log.End();

        Assert.Equal(
            [
                (UnitQueryKind.StaticDataEnd, ""), (UnitQueryKind.StaticRootTable, ""),
                (UnitQueryKind.TypeObjectCache, ""), (UnitQueryKind.ValueTypeDescriptors, ""),
                (UnitQueryKind.MetadataTypeDescriptors, ""),
                (UnitQueryKind.StringLiterals, "end"), (UnitQueryKind.StringLiterals, "start"),
            ],
            dependencies.Select(dependency => (dependency.Kind, dependency.Key)).Order());
    }

    // The structure-marshalling and uninitialized-object tables are recorded whole too, and a
    // descriptor source that publishes neither answers empty tables.
    [Fact]
    public void RuntimeTypeDataTablesAreRecordedWhole()
    {
        var log = new UnitDependencyLog();
        var published = new RecordingTypeDescriptorSource(new RuntimeDataDescriptors(), log);
        var unpublished = new RecordingTypeDescriptorSource(new Descriptors(), log);

        log.Begin();
        Assert.Equal(Marshalled, published.StructMarshalling);
        Assert.Equal(Marshalled, published.StructMarshalling);
        Assert.Equal([Point], published.UninitializedObjectTypes);
        var dependencies = log.End();
        log.Begin();
        Assert.Empty(unpublished.StructMarshalling);
        Assert.Empty(unpublished.UninitializedObjectTypes);
        var empty = log.End();

        Assert.Equal(
            [(UnitQueryKind.StructMarshalling, ""), (UnitQueryKind.UninitializedObjectTypes, "")],
            dependencies.Select(dependency => (dependency.Kind, dependency.Key)).Order());
        Assert.Equal(2, empty.Length);
    }

    [Fact]
    public void RecordedTypeObjectAddressesRecordEachTypeLookedUp()
    {
        var log = new UnitDependencyLog();
        var layout = new RecordingStaticDataLayout(new Data(), log);
        var addresses = layout.TypeObjectAddresses;

        log.Begin();
        Assert.True(addresses.TryGetValue("Program::Point", out var address));
        Assert.False(addresses.TryGetValue("Program::Missing", out _));
        var lookups = log.End();

        Assert.Equal(128, address.Value);
        Assert.Same(addresses, layout.TypeObjectAddresses);
        Assert.Equal(["Program::Missing", "Program::Point"], lookups.Select(dependency => dependency.Key).Order());
        Assert.All(lookups, dependency => Assert.Equal(UnitQueryKind.TypeObjectAddress, dependency.Kind));
    }

    [Fact]
    public void ARecordedLookupRecordsEachKeyAndWhatItFound()
    {
        var log = new UnitDependencyLog();
        var lookup = new RecordingLookup<string, int>(Lookups.Of(new Dictionary<string, int> { ["a"] = 1 }), log,
            UnitQueryKind.ByRefEffects, key => key, static (ref answer, value) => answer.Add(value));

        log.Begin();
        Assert.True(lookup.TryGetValue("a", out var found));
        Assert.False(lookup.TryGetValue("b", out _));
        var lookups = log.End().ToDictionary(dependency => dependency.Key);

        Assert.Equal(1, found);
        Assert.Equal(new UnitLookup<int>(true, 1), lookups["a"].Value);
        Assert.Equal(new UnitLookup<int>(false, 0), lookups["b"].Value);
        Assert.NotEqual(lookups["a"].Answer, lookups["b"].Answer);
    }

    [Fact]
    public void ARecordedMembershipRecordsEachItemAndItsAnswer()
    {
        var log = new UnitDependencyLog();
        var membership = new RecordingMembership<string>(Lookups.Of(new HashSet<string> { "Program::Point" }), log,
            UnitQueryKind.AllocatingConstructedMethod, item => item);

        log.Begin();
        Assert.True(membership.Contains("Program::Point"));
        Assert.False(membership.Contains("Program::Other"));
        var tests = log.End().ToDictionary(dependency => dependency.Key);

        Assert.Equal(["Program::Other", "Program::Point"], tests.Keys.Order());
        Assert.Equal(true, tests["Program::Point"].Value);
        Assert.Equal(false, tests["Program::Other"].Value);
    }

    [Fact]
    public void ReplayingProvidersAnswerByTheKeysTheirRecordersRecorded()
    {
        var definition = new EntityKey(new AssemblyIdentity("Program"), 0x02000002);
        var answers = Answers(
            ((UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(definition)), new ObjectLayout(10, 24, [8])),
            ((UnitQueryKind.StaticDataEnd, ""), 256),
            ((UnitQueryKind.StaticRootTable, ""), 192),
            ((UnitQueryKind.DataSegments, ""), ImmutableArray.Create(new DataSegment(16, [1, 2]))),
            ((UnitQueryKind.StringLiterals, "start"), new ProgramNumber(ProgramNumberKind.StringLiteralsStart, 64)),
            ((UnitQueryKind.StringLiterals, "end"), new ProgramNumber(ProgramNumberKind.StringLiteralsEnd, 96)),
            ((UnitQueryKind.TypeObjectCache, ""), new ProgramNumber(ProgramNumberKind.TypeObjectCache, 1024)),
            ((UnitQueryKind.TypeObjectAddress, "Program::Point"), new UnitLookup<ProgramNumber>(true, new(ProgramNumberKind.TypeObject, 128))),
            ((UnitQueryKind.TypeObjectAddress, "Program::Missing"), new UnitLookup<ProgramNumber>(false, default)),
            ((UnitQueryKind.MemberDescriptorOffsets, "declaring-type-id"), 4),
            ((UnitQueryKind.MemberDescriptorOffsets, "requires-declaring-type"), 8),
            ((UnitQueryKind.ValueTypeDescriptors, ""), Values),
            ((UnitQueryKind.ConstructedTypeDescriptors, ""), ImmutableArray.Create(new ConstructedTypeDescriptorLayout(Point, 9, 1, 24, [8], null))),
            ((UnitQueryKind.MetadataTypeDescriptors, ""), Metadata),
            ((UnitQueryKind.StructMarshalling, ""), Marshalled),
            ((UnitQueryKind.UninitializedObjectTypes, ""), ImmutableArray.Create(Point)));
        var data = new ReplayStaticDataLayout(answers);
        var members = new ReplayMemberDescriptorLayout(answers);
        var descriptors = new ReplayTypeDescriptorSource(answers, UnitAddedLists.None);

        Assert.Equal(24, new ReplayTypeLayoutProvider(answers).GetObjectLayout(definition).Size);
        Assert.Equal(256, data.StaticDataEnd);
        Assert.Equal(192, data.StaticRootTableAddress);
        Assert.Equal(16, Assert.Single(data.DataSegments).Address);
        Assert.Equal((64, 96), (data.StringLiteralsStart.Value, data.StringLiteralsEnd.Value));
        Assert.Equal(1024, data.TypeObjectCacheAddress.Value);
        Assert.True(data.TypeObjectAddresses.TryGetValue("Program::Point", out var point));
        Assert.Equal(128, point.Value);
        Assert.False(data.TypeObjectAddresses.TryGetValue("Program::Missing", out _));
        Assert.Equal(4, members.DeclaringTypeIdOffset);
        Assert.Equal(8, members.RequiresDeclaringTypeOffset);
        Assert.Equal(Values, descriptors.ValueTypeDescriptors);
        Assert.Equal(Metadata, descriptors.MetadataTypeDescriptors);
        Assert.Equal(24, Assert.Single(descriptors.ConstructedTypeDescriptors).ObjectSize);
        Assert.Equal([new(Point, 9)], descriptors.ConstructedTypes);
        Assert.Equal(Marshalled, descriptors.StructMarshalling);
        Assert.Equal([Point], descriptors.UninitializedObjectTypes);
        // What edits added since comes last.
        var added = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Added", false);
        var edited = new ReplayTypeDescriptorSource(answers, new([added], [new(added, 78)], [new(added, 77)]));
        Assert.Equal([.. Metadata, new(added, 77)], edited.MetadataTypeDescriptors);
        Assert.Equal([Point, added], edited.UninitializedObjectTypes);
        Assert.Equal([new(Point, 9), new(added, 78)], edited.ConstructedTypes);
        // An edit may make the first object of a type that the list has: it is there once.
        Assert.Equal([Point, added], new ReplayTypeDescriptorSource(answers, new([Point, added], [], [])).UninitializedObjectTypes);
        // An edit keeps no descriptor of what it adds, so code that reads one more than the type and the number needs a whole compile.
        Assert.Throws<UnitReplayMissException>(() => edited.ConstructedTypeDescriptors);
    }

    [Fact]
    public void ReplayingProvidersMissWhatTheLastCompileDidNotAnswer()
    {
        var answers = Answers();
        var data = new ReplayStaticDataLayout(answers);

        Assert.Throws<UnitReplayMissException>(() => data.StaticDataEnd);
        Assert.Throws<UnitReplayMissException>(() => data.TypeObjectCacheAddress);
        Assert.Throws<UnitReplayMissException>(() => new ReplayMemberDescriptorLayout(answers).GetDescriptorAddress(Field()));
        Assert.Throws<UnitReplayMissException>(() => data.TypeObjectAddresses.TryGetValue("Program::Point", out _));
    }

    [Fact]
    public void AReplayedMembershipAnswersAsTheLastCompileDid()
    {
        var membership = new ReplayMembership<string>(
            Answers(((UnitQueryKind.Finalizable, "Program::Point"), true), ((UnitQueryKind.Finalizable, "Program::Other"), false)),
            UnitQueryKind.Finalizable, item => item);

        Assert.True(membership.Contains("Program::Point"));
        Assert.False(membership.Contains("Program::Other"));
        Assert.Throws<UnitReplayMissException>(() => membership.Contains("Program::Unasked"));
    }

    [Fact]
    public void ReplayedTargetMapsAnswerByKeyByMemberOrWhole()
    {
        IReadOnlyList<string> delegates = ["Func"];
        var answers = Answers(
            ((UnitQueryKind.DispatchCallSite, "site"), new UnitLookup<int>(true, 5)),
            ((UnitQueryKind.DispatchCallSite, "absent"), new UnitLookup<int>(false, 0)),
            ((UnitQueryKind.Finalizable, "type"), true),
            ((UnitQueryKind.DelegateTypes, ""), delegates));
        var maps = Assert.IsAssignableFrom<IUnitTargetMaps>(new ReplayTargetMaps(answers));
        var keyed = maps.Answer(Lookups.NoEntries<string, int>(), UnitQueryKind.DispatchCallSite, key => key,
            static (ref answer, value) => answer.Add(value));
        var membership = maps.Answer(Lookups.NoItems<string>(), UnitQueryKind.Finalizable, item => item);
        var whole = maps.Answer(Lookups.Whole<IReadOnlyList<string>>([]), UnitQueryKind.DelegateTypes,
            static _ => default(UnitAnswer));

        Assert.True(keyed.TryGetValue("site", out var site));
        Assert.Equal(5, site);
        Assert.False(keyed.TryGetValue("absent", out _));
        Assert.True(membership.Contains("type"));
        Assert.Same(delegates, whole.Read());
        Assert.Throws<UnitReplayMissException>(() => keyed.TryGetValue("unasked", out _));
        Assert.Throws<UnitReplayMissException>(() => maps.Answer(Lookups.Whole(ImmutableArray<int>.Empty),
            UnitQueryKind.CallableMethods, static _ => default(UnitAnswer)).Read());
    }

    [Fact]
    public void RecordedTargetMapsRecordEachLookupTestAndRead()
    {
        var log = new UnitDependencyLog();
        var maps = Assert.IsAssignableFrom<IUnitTargetMaps>(new RecordingTargetMaps(log));
        IReadOnlyList<string> delegates = ["Func"];
        var keyed = maps.Answer(Lookups.Of(new Dictionary<string, int> { ["site"] = 5 }), UnitQueryKind.DispatchCallSite,
            key => key, static (ref answer, value) => answer.Add(value));
        var membership = maps.Answer(Lookups.Of(new HashSet<string> { "type" }), UnitQueryKind.Finalizable, item => item);
        var whole = maps.Answer(Lookups.Whole(delegates), UnitQueryKind.DelegateTypes, static _ => GivenAnswer.Of(2, 2));

        log.Begin();
        Assert.True(keyed.TryGetValue("site", out _));
        Assert.True(membership.Contains("type"));
        Assert.Same(delegates, whole.Read());
        var recorded = log.End();

        Assert.Equal([UnitQueryKind.DispatchCallSite, UnitQueryKind.Finalizable, UnitQueryKind.DelegateTypes],
            recorded.Select(dependency => dependency.Kind));
        Assert.Equal(GivenAnswer.Of(2, 2), recorded[2].Answer);
        Assert.Same(delegates, recorded[2].Value);
    }

    private static UnitAnswers Answers(params ((UnitQueryKind Kind, string Key) Query, object Value)[] given) =>
        UnitAnswers.Over(UnitStore.Empty, new NoMethods(), new NoFields())
            .Overlaid(given.ToDictionary(answer => answer.Query, answer => answer.Value), new HashSet<string>());

    private static FieldInstanceModel Field()
    {
        var assembly = new AssemblyIdentity("Program");
        var definition = new FieldDefinitionModel(new(assembly, 0x04000001), new(assembly, 0x02000002), "Value", Point, false);
        return new(definition, Point, Point);
    }

    private sealed class Data : IStaticDataLayout
    {
        public StringLayout GetStringLayout(string value) => new(64, value.Length, 12);
        public int StaticDataEnd => 256;
        public int StaticRootTableAddress => 192;
        public ProgramNumber StringLiteralsStart => new(ProgramNumberKind.StringLiteralsStart, 64);
        public ProgramNumber StringLiteralsEnd => new(ProgramNumberKind.StringLiteralsEnd, 96);
        public ImmutableArray<DataSegment> DataSegments => [];
        public IEntryLookup<string, ProgramNumber> TypeObjectAddresses =>
            Lookups.Of(new Dictionary<string, ProgramNumber> { ["Program::Point"] = new(ProgramNumberKind.TypeObject, 128) });
        public ProgramNumber TypeObjectCacheAddress => new(ProgramNumberKind.TypeObjectCache, 1024);
    }

    private sealed class Descriptors : ITypeDescriptorSource, IEnumMetadataSource
    {
        public ImmutableArray<TypeDescriptorLayout> TypeDescriptors => [];
        public ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors => [];
        public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors => Values;
        public ImmutableArray<MetadataTypeDescriptorLayout> MetadataTypeDescriptors => Metadata;
        public ImmutableArray<EnumMetadataLayout> EnumMetadata => [];
    }

    private sealed class RuntimeDataDescriptors :
        ITypeDescriptorSource, IEnumMetadataSource, IStructMarshallingSource, IUninitializedObjectSource
    {
        public ImmutableArray<TypeDescriptorLayout> TypeDescriptors => [];
        public ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors => [];
        public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors => [];
        public ImmutableArray<MetadataTypeDescriptorLayout> MetadataTypeDescriptors => [];
        public ImmutableArray<EnumMetadataLayout> EnumMetadata => [];
        public ImmutableArray<StructMarshallingLayout> StructMarshalling => Marshalled;
        public ImmutableArray<CliTypeIdentity> UninitializedObjectTypes => [Point];
    }

    private sealed class NoMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }

    private sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
    }
}

// A replayed query's argument is rebuilt from the identities its method names, then from
// the program's; the method's shadow the program's.
public sealed class UnitQueryArgumentsTests
{
    private static readonly CliTypeIdentity Own = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Own", false);
    private static readonly CliTypeIdentity Shared = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Shared", false);

    [Fact]
    public void AMethodsIdentitiesShadowTheProgramsWhenLookedUp()
    {
        var method = new UnitQueryArguments(Lookups.Of(new Dictionary<string, CliTypeIdentity> { ["T"] = Own }),
            Lookups.Of(new Dictionary<string, FieldInstanceModel>()), Lookups.Of(new Dictionary<string, MethodInstanceModel>()))
        {
            Definitions = [new(new AssemblyIdentity("Program"), 0x04000001)],
        };
        var program = new UnitQueryArguments(
            Lookups.Of(new Dictionary<string, CliTypeIdentity> { ["T"] = Shared, ["U"] = Shared }),
            Lookups.Of(new Dictionary<string, FieldInstanceModel>()), Lookups.Of(new Dictionary<string, MethodInstanceModel>()));

        var types = method.Before(program).Types;

        Assert.True(types.TryGetValue("T", out var own));
        Assert.Same(Own, own);
        Assert.True(types.TryGetValue("U", out var shared));
        Assert.Same(Shared, shared);
        Assert.False(types.TryGetValue("V", out _));
        Assert.Equal(method.Definitions, method.Before(program).Definitions);
    }
}

// The target views a unit's emission reads: a whole read records one query, and function
// indices pass through.
public sealed class UnitTargetViewTests
{
    [Fact]
    public void ARecordedTargetRecordsEachPlanEntryWithWhatItHolds()
    {
        var method = new EntityKey(new AssemblyIdentity("Program"), 0x06000001);
        var group = new StructuredExceptionGroupKey(method, null, new(1));
        var log = new UnitDependencyLog();
        var target = EmitterTestSupport.CreateInstructionModuleTarget() with
        {
            StaticInitializerGuards = Lookups.Of(new Dictionary<string, StaticInitializerGuard>
            {
                ["direct"] = new(240, method, null),
                ["constructed"] = new(240, null, "constructed"),
            }),
            ExceptionMetadata = Lookups.Of(new Dictionary<StructuredExceptionGroupKey, ExceptionGroupMetadata>
            {
                [group] = new(512, 2, hasFilters: true),
            }),
            StackTraceLookups = StackTraceMethodLookups.Of(StackTraceMethodPlan.Disabled with
            {
                LocationSymbols = ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty
                    .Add(9, [new(0, 100), new(20, 101)]),
            }),
        };

        log.Begin();
        var view = UnitTargetViews.Recording(target, log);
        Assert.True(view.StaticInitializerGuards.TryGetValue("direct", out _));
        Assert.True(view.StaticInitializerGuards.TryGetValue("constructed", out _));
        Assert.True(view.ExceptionMetadata.TryGetValue(group, out var metadata));
        Assert.True(view.StackTraceLookups.LocationSymbols.TryGetValue(new(method, null, Numbers.TracedMethod(9)), out var symbols));
        var recorded = log.End().ToDictionary(dependency => (dependency.Kind, dependency.Key));

        Assert.Equal(512, metadata.Address.Value);
        Assert.Equal(2, symbols.Length);
        // A guard's answer names whether it calls the definition or a constructed owner.
        Assert.NotEqual(recorded[(UnitQueryKind.StaticInitializerGuard, "direct")].Answer,
            recorded[(UnitQueryKind.StaticInitializerGuard, "constructed")].Answer);
        Assert.Contains((UnitQueryKind.ExceptionMetadata, UnitTargetKeys.ExceptionGroup(group)), recorded.Keys);
        Assert.Contains((UnitQueryKind.StackTraceLocationSymbols, "d:Program:0x06000001"), recorded.Keys);
    }

    [Fact]
    public void AWholeReadRecordsItsReadAndAnswersAsItsSource()
    {
        var log = new UnitDependencyLog();
        IReadOnlyDictionary<string, int> methods = new Dictionary<string, int> { ["m"] = 3 };
        var read = new RecordingWholeRead<IReadOnlyDictionary<string, int>>(Lookups.Whole(methods), log,
            UnitQueryKind.CallableMethods, static map => GivenAnswer.Of((ulong)map.Count, 1));

        log.Begin();
        Assert.Same(methods, read.Read());
        Assert.Same(methods, read.Read());
        var recorded = log.End();

        // The log keeps a query once however often the method asks it.
        Assert.Equal(GivenAnswer.Of(1, 1), Assert.Single(recorded).Answer);
    }

    [Fact]
    public void AReplayMissCarriesWhatTheLastCompileDidNotAnswer()
    {
        var inner = new InvalidDataException("damaged");

        Assert.Equal("missed", new UnitReplayMissException("missed", inner).Message);
        Assert.Same(inner, new UnitReplayMissException("missed", inner).InnerException);
        Assert.NotNull(new UnitReplayMissException().Message);
    }

    // An answer given for an edited method's own facts must be of the type asked for, as a
    // kept one must; a reference-typed answer cannot be taken as absent.
    [Fact]
    public void AnAnswerOfAnotherTypeIsAMiss()
    {
        var answers = UnitAnswers.Over(UnitStore.Empty, new NoMethods(), new NoFields()).Overlaid(
            new Dictionary<(UnitQueryKind Kind, string Key), object> { [(UnitQueryKind.StringTypeId, "")] = "two" },
            new HashSet<string> { "caller" });

        Assert.Throws<UnitReplayMissException>(() => answers.Get<int>(UnitQueryKind.StringTypeId, ""));
        Assert.Equal(default, answers.Get<UnitLookup<int>>(UnitQueryKind.DispatchCallSite, "caller@4"));
        Assert.Throws<UnitReplayMissException>(() => answers.Get<string>(UnitQueryKind.TypeTestSite, "caller@8"));
    }

    // Written by identity, so a compile writes the same bytes in whatever order its methods were emitted.
    [Fact]
    public void FunctionIndicesAreWrittenByIdentity()
    {
        KeyValuePair<string, int>[] functions = [new("Program::Run", 3), new("Program::Main", 4), new("Helper::Go", 5)];

        Assert.Equal(UnitFunctionIndices.Write(functions, importedFunctions: 2),
            UnitFunctionIndices.Write([.. functions.Reverse()], importedFunctions: 2));
    }

    [Theory]
    [InlineData("magic")]
    [InlineData("version")]
    [InlineData("count")]
    [InlineData("imported")]
    public void FunctionIndicesOfAnotherFormatReadAsNone(string damage)
    {
        var bytes = UnitFunctionIndices.Write([new("Program::Run", 3)], importedFunctions: 2);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(damage switch
        {
            "magic" => 0,
            "version" => 4,
            "imported" => 8,
            _ => 12,
        }), damage == "version" ? 99 : -1);

        Assert.Empty(UnitFunctionIndices.Read(bytes).Functions);
    }

    private sealed class NoMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }

    private sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
    }
}
