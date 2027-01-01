// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// Methods, root maps, units and stores for the compile's unit actors, in memory.
internal static class UnitActorFixture
{
    internal static readonly AssemblyIdentity Assembly = new("UnitActors");
    internal static readonly CliTypeIdentity Program = CliTypeIdentity.Named(Assembly, "Tests", "Program", isValueType: false);
    internal static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Assembly, "Tests", "Point", isValueType: true);

    // static int M() { Point local; return 1; }, after an instruction naming the given
    // operand, if any.
    internal static ManagedMethodBody Method(int token = 0x06000001, CilOperand? naming = null)
    {
        var definition = new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001),
            "M" + token.ToString("x", CultureInfo.InvariantCulture), true, MethodSignatureModel.Create(CliValueKind.I4), 0);
        var instance = new MethodInstanceModel(definition, Program, [], definition.Signature);
        var start = naming is null ? 0 : 1;
        CilInstruction[] prefix = naming is null ? [] : [new CilInstruction(0, 1, CilOperation.Nop, naming)];
        var body = new CilMethodBody(definition, 1, [CliValueKind.ValueType],
        [
            .. prefix,
            new CilInstruction(start, start + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            new CilInstruction(start + 1, start + 2, CilOperation.Return, new CilOperand.None()),
        ])
        {
            MethodInstance = instance,
            LocalSignatureTypes = [Point],
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new(instance, new ValidatedControlFlowGraph(graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(0, []),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(0, [])));
    }

    internal static string Name(ManagedMethodBody method) => method.Method.CanonicalName;

    internal static StructuredMethod Structured(ManagedMethodBody method) => new(
        StructuredMethodHeader.Of(method.Body), new(0), ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
        StructuredSequence.Empty, [], ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
        ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);

    // A root map with a safepoint at the given offset, and an anchor of the given type.
    internal static MethodRootMap RootMap(ManagedMethodBody method, int safepoint = 1, CliTypeIdentity? anchor = null) =>
        new(method.Method.Definition.Key, ImmutableDictionary<RootSource, int>.Empty.Add(new(RootSourceKind.Local, 0), 0),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(safepoint, new(safepoint, [new(RootSourceKind.Local, 0)], [])))
        {
            AnchorPlan = anchor is null
                ? StackStorageAnchorPlan.Empty
                : new([new(new(StackStorageLocationKind.Local, 0), anchor)],
                    ImmutableDictionary<int, ImmutableArray<StackStorageAnchorAssignment>>.Empty),
        };

    internal static CompiledUnitInputs Inputs(params ManagedMethodBody[] methods) =>
        Inputs(UnitStore.Empty, methods);

    // Where the last compile kept the units of the given store.
    internal static CompiledUnitInputs Inputs(UnitStore kept, params ManagedMethodBody[] methods) =>
        new(UnitMethodBodies.Index(methods, []), "Wasm32/Speed/Disabled", FrozenDictionary<string, UnitFingerprint>.Empty,
            new KeptUnitInputReader(kept));

    // The method as the next compile has it: its facts, and a body no one may read.
    internal static ManagedMethodBody Unread(ManagedMethodBody method) => ManagedMethodBody.From(method.Method, new KeptBody(method.Facts));

    private sealed class KeptBody(MethodBodyFacts facts) : IMethodBodySource
    {
        public ValidatedControlFlowGraph ControlFlow => throw new InvalidOperationException("A kept body was read.");

        public MethodBodyFacts Facts => facts;

        public CilMethodBody Settled => throw new NotSupportedException();

        public bool WasRead => false;
    }

    internal static CompiledUnitState State(params ManagedMethodBody[] methods) => State(null, methods);

    internal static CompiledUnitState State(System.Collections.Concurrent.ConcurrentBag<ImmutableArray<UnitDependency>>? unitless, params ManagedMethodBody[] methods) => new("units")
    {
        Inputs = Inputs(methods),
        AskedWithoutUnit = unitless,
    };

    // A unit of the method, its input as the state fingerprints it.
    internal static CompiledUnit Unit(CompiledUnitState state, ManagedMethodBody method, MethodRootMap rootMap,
        ImmutableArray<UnitDependency> queries = default, ImmutableArray<UnitRelocation> relocations = default,
        byte[]? body = null) =>
        new(Name(method), state.Inputs.Of(Name(method), rootMap)!.Value, queries.IsDefault ? [] : queries,
            [.. body ?? [0x00, 0x41, 0x01, 0x0B]], relocations.IsDefault ? [] : relocations, 2)
        {
            FunctionName = "f",
            Result = CliValueKind.I4,
        };

    // One segment per list, in order; each segment's bytes by sequence.
    internal static (UnitStore Store, Dictionary<int, byte[]> Segments) Segments(params CompiledUnit[][] segments)
    {
        var bytes = new Dictionary<int, byte[]>();
        var manifestSegments = new List<UnitManifestSegment>();
        var entries = new List<UnitManifestEntry>();
        for (var index = 0; index < segments.Length; index++)
        {
            var writer = new UnitSegmentWriter();
            foreach (var unit in segments[index]) writer.Add(unit);
            bytes[index + 1] = Pinned(writer);
            manifestSegments.Add(UnitActorFixture.Listed(index + 1, writer));
            var ordinal = index;
            entries.AddRange(writer.Entries.Select(entry => new UnitManifestEntry(entry.Hash, ordinal, entry.Offset)));
        }
        var manifest = UnitManifestFormat.Write(manifestSegments, entries, segments.Length + 1);
        return (UnitStoreReader.Read(manifest, sequence => new PinnedUnitSegmentMemory(bytes[sequence])), bytes);
    }

    // A segment whose units are all listed.
    internal static UnitManifestSegment Listed(int sequence, UnitSegmentWriter writer) =>
        new(sequence, writer.Count, writer.Length, writer.QueryCount, UnitQueryBits.All(writer.QueryCount), []);

    internal static UnitStore Store(params CompiledUnit[] units) => Segments([units]).Store;

    // The unit's record with a negative count, which reads as corrupt.
    internal static UnitStore Corrupt(CompiledUnit unit)
    {
        var (store, segments) = Segments([unit]);
        var location = store.Find(unit.Identity)!.Value;
        store.Dispose();
        var segment = segments[1];
        var queries = BinaryPrimitives.ReadInt32LittleEndian(segment.AsSpan(12));
        var records = BinaryPrimitives.ReadInt64LittleEndian(segment.AsSpan(56));
        BinaryPrimitives.WriteInt32LittleEndian(segment.AsSpan((int)records + location.Offset + 56), -1);
        return UnitStoreReader.Read(UnitManifestFormat.Write([new(1, 1, segment.Length, queries, UnitQueryBits.All(queries), [])],
            [new(UnitStoreFormat.HashOf(unit.Identity), 0, location.Offset)], 2), _ => new PinnedUnitSegmentMemory(segment));
    }

    // The units a state's emitted segments hold, in the order they were written.
    internal static List<CompiledUnit> Emitted(CompiledUnitState state)
    {
        var units = new List<CompiledUnit>();
        foreach (var writer in state.EmittedSegments.Writers.Where(writer => writer.Count != 0))
        {
            using var segment = UnitSegmentReader.Read(0, new PinnedUnitSegmentMemory(Pinned(writer)))!;
            units.AddRange(writer.Entries.Select(entry => UnitActorFixture.Read(segment, segment.Record(entry.Offset))));
        }
        return units;
    }

    internal static UnitCodeRenumberer Renumberer => new(new ProgramNumberOrderer());

    // The unit at an offset, with the numbers it has now.
    internal static CompiledUnit Read(UnitSegment segment, UnitRecord record) =>
        new UnitRecordReader(Renumberer, new UnitBodyRewriter()).Read(segment, record);

    internal static CompiledUnitPublisher Publisher(CompiledUnitState state) =>
        new(state, new UnitAskedQueryReader(), new UnitRecordReader(Renumberer, new UnitBodyRewriter()));

    internal static byte[] Pinned(UnitSegmentWriter writer)
    {
        var bytes = GC.AllocateUninitializedArray<byte>(checked((int)writer.Length), pinned: true);
        using var stream = new MemoryStream(bytes, writable: true);
        writer.WriteTo(stream);
        return bytes;
    }

    internal static WasmFunctionSymbols Symbols(params (uint Index, string Symbol)[] functions) => new(
        functions.ToFrozenDictionary(function => function.Index, function => function.Symbol),
        functions.ToFrozenDictionary(function => function.Symbol, function => function.Index, StringComparer.Ordinal));

    internal static ManagedBodyEmission Emission(byte[] body, FilterEnvironmentLayout? environment = null) => new(
        new("f", WasmFunctionType.Create(CliValueKind.I4), body) { IsNoInlining = true, CallSites = [0, 5] }, "env",
        environment ?? FilterEnvironmentLayout.Empty,
        new("record", "key", new(body, 2, 0, null, "key", FilterEnvironmentLayout.Empty,
            ImmutableDictionary<int, int>.Empty.Add(0, 1))))
    {
        Dependencies = [new(UnitQueryKind.StringTypeId, "", GivenAnswer.Of(5, 6))],
    };
}

// A unit's input is its method's analyzed body, the structuring policy and its root map.
public sealed class CompiledUnitStateTests
{
    [Fact]
    public void AMethodWithoutAnAnalyzedBodyHasNoInput()
    {
        var method = UnitActorFixture.Method();

        Assert.Null(UnitActorFixture.State().Inputs.Of(UnitActorFixture.Name(method), UnitActorFixture.RootMap(method)));
    }

    // Fingerprinted once per root map: another map is another input.
    [Fact]
    public void AnInputIsTheBodyPolicyAndRootMap()
    {
        var method = UnitActorFixture.Method();
        var state = UnitActorFixture.State(method);
        var map = UnitActorFixture.RootMap(method);

        var input = state.Inputs.Of(UnitActorFixture.Name(method), map);

        Assert.Equal(input, state.Inputs.Of(UnitActorFixture.Name(method), map));
        Assert.NotEqual(input, state.Inputs.Of(UnitActorFixture.Name(method), UnitActorFixture.RootMap(method, safepoint: 2)));
        using var otherPolicy = new CompiledUnitState("units")
        {
            Inputs = new(state.Inputs.Bodies, "Wasm64/Speed/Disabled", FrozenDictionary<string, UnitFingerprint>.Empty, new KeptUnitInputReader(UnitStore.Empty)),
        };
        Assert.NotEqual(input, otherPolicy.Inputs.Of(UnitActorFixture.Name(method), map));
    }

    // Such a body is what its unit was compiled from.
    [Fact]
    public void ABodyTheLastCompileKeptHasItsUnitsInput()
    {
        var method = UnitActorFixture.Method();
        var map = UnitActorFixture.RootMap(method);
        var state = UnitActorFixture.State(method);
        var kept = UnitActorFixture.Unread(method);

        Assert.Equal(state.Inputs.Of(UnitActorFixture.Name(method), map),
            UnitActorFixture.Inputs(UnitActorFixture.Store(UnitActorFixture.Unit(state, method, map)), kept).Of(UnitActorFixture.Name(method), map));
        Assert.Null(UnitActorFixture.Inputs(kept).Of(UnitActorFixture.Name(method), map));
    }

    [Fact]
    public void ASymbolResolvesToItsFunctionOnceTheModuleIsPlanned()
    {
        using var state = UnitActorFixture.State();

        Assert.False(state.TryResolve("method:Callee", out _));
        state.Symbols = UnitActorFixture.Symbols((7, "method:Callee"));
        Assert.True(state.TryResolve("method:Callee", out var index));
        Assert.Equal(7u, index);
    }
}

// An emitted method is kept as a unit when its body can be rebound in a later module: every
// function it calls has a stable name; a restored one stays where it is.
public sealed class CompiledUnitCapturerTests
{
    private static readonly byte[] Body = [0x00, 0x10, 0x07, 0x41, 0x03, 0x0B];

    private static readonly ImmutableArray<WasmIndexOperand> Calls =
    [
        new(2, 1, WasmIndexSpace.Function, 7, false),
        new(4, 1, WasmIndexSpace.Type, 3, false),
    ];

    private static (CompiledUnitState State, ManagedBodyEmission Emission, MethodRootMap RootMap, string Identity) Captured(
        Action<CompiledUnitState, string>? arrange = null, ManagedBodyEmission? emission = null, Scanner? scanner = null,
        bool body = true, bool prepare = false,
        System.Collections.Concurrent.ConcurrentBag<ImmutableArray<UnitDependency>>? unitless = null)
    {
        var method = UnitActorFixture.Method();
        var state = body ? UnitActorFixture.State(unitless, method) : UnitActorFixture.State(unitless);
        state.Symbols = UnitActorFixture.Symbols((7, "method:Callee"));
        var identity = UnitActorFixture.Name(method);
        arrange?.Invoke(state, identity);
        var rootMap = UnitActorFixture.RootMap(method);
        emission ??= UnitActorFixture.Emission(Body);
        if (prepare) new CompiledUnitPreparer(state).Prepare([(identity, emission)]);
        new CompiledUnitCapturer(state, scanner ?? new Scanner(Calls), new UnitNumberPlacer(), new NoGroups())
            .Capture(identity, emission, UnitActorFixture.Structured(method), rootMap);
        return (state, emission, rootMap, identity);
    }

    [Fact]
    public void AnEmittedMethodIsKeptWithItsRelocationsByName()
    {
        var (state, emission, _, identity) = Captured();

        var unit = Assert.Single(UnitActorFixture.Emitted(state));
        Assert.Equal(1, state.Emitted);
        Assert.Equal(identity, unit.Identity);
        Assert.Equal([("method:Callee", 2), ("Type:3", 4)], unit.Relocations.Select(relocation => (relocation.Symbol, relocation.Offset)));
        Assert.Equal(Body, unit.Body);
        Assert.Equal(("f", CliValueKind.I4, true, "env", 2), (unit.FunctionName, unit.Result, unit.IsNoInlining, unit.EnvironmentKey,
            unit.InstructionCount));
        Assert.Equal(emission.Dependencies, unit.Dependencies);
        Assert.Equal([0, 5], unit.CallSites);
        Assert.Empty(unit.ExceptionGroups!.Value);
        // No root-map analysis recorded what it read: the unit keeps no root map.
        Assert.Null(unit.RootMap);
        Assert.Empty(unit.RootMapDependencies);
    }

    [Fact]
    public void ARootMapIsKeptWithTheFactsItsAnalysisRead()
    {
        ImmutableArray<UnitDependency> facts = [new(UnitQueryKind.AllocatingMethod, "UnitActors:0x06000002", GivenAnswer.Of(1, 1))];

        var (state, _, rootMap, _) = Captured((state, identity) => state.RootMapDependencies[identity] = facts);

        var unit = Assert.Single(UnitActorFixture.Emitted(state));
        Assert.Equal(UnitRootMapWriter.Write(rootMap), unit.RootMap);
        Assert.Equal(facts, unit.RootMapDependencies);
    }

    // Preparing a unit, with its root map's facts when this compile recorded them, changes nothing it writes.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APreparedUnitWritesTheBytesOfOneCapturedInTurn(bool rooted)
    {
        ImmutableArray<UnitDependency> facts = [new(UnitQueryKind.AllocatingMethod, "UnitActors:0x06000002", GivenAnswer.Of(1, 1))];
        void Arrange(CompiledUnitState state, string identity)
        {
            if (rooted) state.RootMapDependencies[identity] = facts;
        }

        var (inTurn, _, _, _) = Captured(Arrange);
        var (prepared, _, _, _) = Captured(Arrange, prepare: true);

        Assert.Equal(rooted, Assert.Single(UnitActorFixture.Emitted(prepared)).RootMap is not null);
        Assert.Equal(UnitActorFixture.Pinned(inTurn.EmittedSegments.Writers[^1]),
            UnitActorFixture.Pinned(prepared.EmittedSegments.Writers[^1]));
    }

    // A root map taken from a unit keeps that unit's facts; one whose unit cannot be read keeps none.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARootMapTakenFromAUnitKeepsThatUnitsFacts(bool corrupt)
    {
        var method = UnitActorFixture.Method();
        ImmutableArray<UnitDependency> facts = [new(UnitQueryKind.AllocatingMethod, "UnitActors:0x06000002", GivenAnswer.Of(1, 1))];

        var (state, _, rootMap, _) = Captured((state, identity) =>
        {
            var source = UnitActorFixture.Unit(state, method, UnitActorFixture.RootMap(method)) with
            {
                RootMap = UnitRootMapWriter.Write(UnitActorFixture.RootMap(method)),
                RootMapDependencies = facts,
            };
            using (var healthy = UnitActorFixture.Store(source)) state.RootMapSources[identity] = healthy.Find(identity)!.Value;
            state.Store = corrupt ? UnitActorFixture.Corrupt(source) : UnitActorFixture.Store(source);
        });

        var unit = Assert.Single(UnitActorFixture.Emitted(state));
        Assert.Equal(corrupt ? null : UnitRootMapWriter.Write(rootMap), unit.RootMap);
        Assert.Equal(corrupt ? [] : facts, unit.RootMapDependencies);
    }

    [Fact]
    public void ARootMapTakenFromAUnitWhoseSegmentDidNotOpenKeepsNone()
    {
        var (state, _, _, _) = Captured((state, identity) =>
        {
            state.Store = UnitStoreReader.Read(UnitManifestFormat.Write([new(1, 1, 64, 0, [], [])], [new(UnitStoreFormat.HashOf(identity), 0, 64)], 2),
                _ => null);
            state.RootMapSources[identity] = new UnitLocation(0, 64);
        });

        var unit = Assert.Single(UnitActorFixture.Emitted(state));
        Assert.Null(unit.RootMap);
        Assert.Empty(unit.RootMapDependencies);
    }

    [Fact]
    public void ARestoredMethodStaysInItsUnit()
    {
        var location = new UnitLocation(0, 64);
        var restored = UnitActorFixture.Emission(Body) with { Unit = location };

        var (state, _, _, _) = Captured(emission: restored);

        Assert.Equal(1, state.Restored);
        Assert.Equal([location], state.Carried);
        Assert.Equal(0, state.EmittedSegments.Count);
    }

    // Each reason a body cannot be rebound later keeps it from being a unit.
    [Theory]
    [InlineData("filter environment")]
    [InlineData("unscannable")]
    [InlineData("unnamed function")]
    [InlineData("no body")]
    public void ABodyThatCannotBeReboundIsNotKept(string reason)
    {
        var (state, _, _, _) = reason switch
        {
            "filter environment" => Captured(emission: UnitActorFixture.Emission(Body, FilterEnvironmentLayout.Empty with { Size = 8 })),
            "unscannable" => Captured(scanner: new Scanner(null)),
            "unnamed function" => Captured((state, _) => state.Symbols = WasmFunctionSymbols.Empty),
            _ => Captured(body: false),
        };

        Assert.Equal(0, state.EmittedSegments.Count);
        Assert.Equal(1, state.Emitted);
    }

    // A later compile that takes edits asks for what such a method asked, its root map's analysis included.
    [Theory]
    [InlineData("filter environment", true)]
    [InlineData("no body", true)]
    [InlineData("a unit", false)]
    public void WhatAMethodWithoutAUnitAskedIsHandedOver(string kind, bool handsOver)
    {
        ImmutableArray<UnitDependency> facts = [new(UnitQueryKind.AllocatingMethod, "UnitActors:0x06000002", GivenAnswer.Of(1, 1))];
        var filtered = UnitActorFixture.Emission(Body, kind == "filter environment" ? FilterEnvironmentLayout.Empty with { Size = 8 } : FilterEnvironmentLayout.Empty);

        var (state, emission, _, _) = Captured((state, identity) => state.RootMapDependencies[identity] = facts, filtered, body: kind != "no body", unitless: []);

        Assert.Equal(handsOver ? [[.. emission.Dependencies, .. facts]] : [], state.AskedWithoutUnit!);
        Assert.Equal(handsOver ? 0 : 1, state.EmittedSegments.Count);
    }

    // Without a directory, units are off: nothing is kept or carried.
    [Fact]
    public void WithoutADirectoryNothingIsKept()
    {
        var method = UnitActorFixture.Method();
        using var state = new CompiledUnitState(null) { Inputs = UnitActorFixture.Inputs(method) };
        var capturer = new CompiledUnitCapturer(state, new Scanner(Calls), new UnitNumberPlacer(), new NoGroups());

        capturer.Capture(UnitActorFixture.Name(method), UnitActorFixture.Emission(Body), UnitActorFixture.Structured(method),
            UnitActorFixture.RootMap(method));
        capturer.Capture(UnitActorFixture.Name(method), UnitActorFixture.Emission(Body) with { Unit = new(0, 64) },
            UnitActorFixture.Structured(method), UnitActorFixture.RootMap(method));

        Assert.Equal(0, state.EmittedSegments.Count);
        Assert.Empty(state.Carried);
        Assert.Equal((1, 1), (state.Emitted, state.Restored));
    }

    internal sealed class Scanner(ImmutableArray<WasmIndexOperand>? operands) : IWasmIndexOperandScanner
    {
        public ImmutableArray<WasmIndexOperand> Scan(ReadOnlySpan<byte> body) =>
            operands ?? throw new InvalidDataException("An instruction cannot be decoded.");
    }

    private sealed class NoGroups : IUnitExceptionGroupDescriber
    {
        public ImmutableArray<UnitExceptionGroup>? Describe(StructuredMethod method, ImmutableArray<CilExceptionRegion> regions) => [];
    }
}

// Every environment part makes a filter environment; where an empty one sits does not.
public sealed class FilterEnvironmentLayoutTests
{
    [Fact]
    public void AnEnvironmentIsEmptyWithoutAFrameRootsCapturesOrAnchors()
    {
        Assert.True(FilterEnvironmentLayout.Empty.IsEmpty);
        Assert.True((FilterEnvironmentLayout.Empty with { RootFrameOffset = 16, ParentRootFrameOffset = 8 }).IsEmpty);
        Assert.False((FilterEnvironmentLayout.Empty with { Size = 8 }).IsEmpty);
        Assert.False((FilterEnvironmentLayout.Empty with { RootSlotCount = 1 }).IsEmpty);
        Assert.False((FilterEnvironmentLayout.Empty with { AnchorOffsets = ImmutableDictionary<int, int>.Empty.Add(0, 8) }).IsEmpty);
        Assert.False((FilterEnvironmentLayout.Empty with
        {
            Captures = ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(default, default!),
        }).IsEmpty);
    }
}

// Publishing keeps restored units where they are and writes emitted ones into one new
// segment; mostly dead segments, and all but the largest once there are too many, merge in.
public sealed class CompiledUnitPublisherTests
{
    private static CompiledUnit Unit(string identity, int size = 4) => new(identity, new(1, 1), [],
        [.. Enumerable.Repeat((byte)0x01, size)], [], 1)
    {
        FunctionName = identity,
    };

    // Publishes with the given units carried and captured; the store the change gives.
    private static (UnitStoreChange Change, UnitStore Next) Publish(CompiledUnit[][] segments, string[] carried,
        CompiledUnit[] captured, Action<CompiledUnitState>? arrange = null,
        long segmentCapacity = EmittedUnitSegments.SegmentCapacity, long sectionLimit = UnitSegmentWriter.SectionLimit)
    {
        var (store, bytes) = UnitActorFixture.Segments(segments);
        var state = new CompiledUnitState("units") { Store = store, EmittedSegments = new(segmentCapacity, sectionLimit) };
        foreach (var identity in carried) state.Carried.Add(store.Find(identity)!.Value);
        foreach (var unit in captured) state.EmittedSegments.Add(unit);
        arrange?.Invoke(state);

        UnitActorFixture.Publisher(state).Publish();

        var change = state.Change!.Value;
        foreach (var segment in change.Segments) bytes[segment.Sequence] = UnitActorFixture.Pinned(segment.Writer!);
        return (change, change.Manifest is { } manifest
            ? UnitStoreReader.Read(manifest, sequence => new PinnedUnitSegmentMemory(bytes[sequence]))
            : UnitStore.Empty);
    }

    [Fact]
    public void AStoreWhoseUnitsAreAllRestoredIsUnchanged()
    {
        var (change, _) = Publish([[Unit("A"), Unit("B")]], ["A", "B"], []);

        Assert.Null(change.Manifest);
        Assert.Empty(change.Segments);
        Assert.StartsWith("restored 0 renumbered 0 emitted 0 kept 2 in 1 segments;", change.Summary, StringComparison.Ordinal);
    }

    // Every unit was restored, but with other numbers: the manifest says them, and the segment stays as it is.
    [Fact]
    public void MovedNumbersRewriteTheManifestAlone()
    {
        CompiledUnit[] units = [Numbered("A", 5), Numbered("B", 6)];

        var (change, next) = Publish([units], ["A", "B"], [], state => Give(state.Store.Segments[0]!, 70, 80));

        Assert.Empty(change.Segments);
        Assert.Equal([70, 80], Enumerable.Range(0, 2).Select(next.Segments[0]!.Numbers.Now));
    }

    // Units that move to the new segment are written with the numbers they have now.
    [Fact]
    public void AMergedUnitIsWrittenWithItsNumbersNow()
    {
        var (change, next) = Publish([[Numbered("A", 5), Unit("B"), Unit("C")]], ["A"], [Unit("D")],
            state => Give(state.Store.Segments[0]!, 70));

        Assert.Equal(2, Assert.Single(change.Segments).Count);
        var segment = next.Segments[next.Find("A")!.Value.Segment]!;
        var merged = UnitActorFixture.Read(segment, segment.Record(next.Find("A")!.Value.Offset));
        Assert.False(segment.Numbers.HasMoved);
        Assert.Equal([0x00, 0x41, 0xC6, 0x00, 0x0B], merged.Body);
        Assert.Equal([Numbers.Type(70)], Assert.Single(merged.Dependencies).Answer.Numbers);
    }

    // A unit whose code is i32.const <type>; end, and the query that gave the number.
    private static CompiledUnit Numbered(string identity, int type) => new(identity, new(1, 1),
        [new(UnitQueryKind.ObjectLayout, identity, GivenAnswer.Of(1, 1, Numbers.Type(type)))], [0x00, 0x41, (byte)type, 0x0B], [], 1)
    {
        FunctionName = identity,
        Numbers = new([new(2, 1, new(Numbers.Type(type)))], []),
    };

    private static void Give(UnitSegment segment, params int[] types)
    {
        for (var id = 0; id < types.Length; id++) segment.Take(id, GivenAnswer.Of(1, 1, Numbers.Type(types[id])));
    }

    // Units no longer restored drop out of the manifest; their segments stay while mostly live.
    [Fact]
    public void ADroppedUnitRewritesTheManifestAlone()
    {
        var (change, next) = Publish([[Unit("A"), Unit("B"), Unit("C"), Unit("D")], [Unit("E")]], ["A", "C", "E"], []);

        Assert.Empty(change.Segments);
        Assert.Equal([1, 2], change.LiveSequences.Order());
        string[] kept = ["A", "C", "E"], dropped = ["B", "D"];
        Assert.All(kept, identity => Assert.NotNull(next.Find(identity)));
        Assert.All(dropped, identity => Assert.Null(next.Find(identity)));
    }

    // An emitted unit replaces the restored one of its method.
    [Fact]
    public void EmittedUnitsGoIntoTheNewSegmentWithMostlyDeadSegmentsMerged()
    {
        var (change, next) = Publish([[Unit("A"), Unit("B"), Unit("C")], [Unit("D"), Unit("E")]], ["A", "D", "E"],
            [Unit("E", size: 8), Unit("F")]);

        var added = Assert.Single(change.Segments);
        Assert.Equal(3, added.Sequence);
        Assert.Equal(3, added.Count);
        Assert.Equal([2, 3], change.LiveSequences.Order());
        Assert.Equal(next.Find("F")!.Value.Segment, next.Find("A")!.Value.Segment);
        Assert.Equal(8, next.Segments[next.Find("E")!.Value.Segment]!.Record(next.Find("E")!.Value.Offset).Body.Length);
        Assert.NotEqual(next.Find("D")!.Value.Segment, next.Find("A")!.Value.Segment);
    }

    // A compile writes as many segments as its units need, each under its own sequence (issue 229):
    // one reaching the capacity, or declining a unit as full, starts another.
    [Theory]
    [InlineData(1, UnitSegmentWriter.SectionLimit, 3)]
    [InlineData(EmittedUnitSegments.SegmentCapacity, UnitStoreFormat.FixedRecordSize * 3 / 2, 3)]
    [InlineData(EmittedUnitSegments.SegmentCapacity, UnitSegmentWriter.SectionLimit, 1)]
    public void ACompileWritesAsManySegmentsAsItsUnitsNeed(long segmentCapacity, long sectionLimit, int added)
    {
        var (change, next) = Publish([[Unit("A")]], ["A"], [Unit("E"), Unit("F"), Unit("G")],
            segmentCapacity: segmentCapacity, sectionLimit: sectionLimit);

        Assert.Equal(added, change.Segments.Length);
        Assert.Equal(Enumerable.Range(2, added), change.Segments.Select(segment => segment.Sequence));
        Assert.Equal([1, .. Enumerable.Range(2, added)], change.LiveSequences.Order());
        Assert.All(Published, identity => Assert.NotNull(next.Find(identity)));
    }

    private static readonly string[] Published = ["A", "E", "F", "G"];

    // A unit that no segment could hold is not kept; the others are.
    [Fact]
    public void AUnitNoSegmentCanHoldIsNotKept()
    {
        var (change, next) = Publish([[Unit("A")]], ["A"], [Unit("E")], sectionLimit: 1);

        Assert.Empty(change.Segments);
        Assert.Null(next.Find("E"));
        Assert.NotNull(next.Find("A"));
    }

    // Once the segments would reach their budget, all but the largest merge into the new one.
    [Fact]
    public void TooManySegmentsMergeIntoTheNewOneButTheLargest()
    {
        var segments = Enumerable.Range(0, 16).Select(index => new[] { Unit($"U{index}", index == 5 ? 64 : 4) }).ToArray();

        var (change, next) = Publish(segments, [.. segments.Select(segment => segment[0].Identity)], [Unit("New")]);

        Assert.Equal(16, Assert.Single(change.Segments).Count);
        Assert.Equal([6, 17], change.LiveSequences.Order());
        Assert.All(segments, segment => Assert.NotNull(next.Find(segment[0].Identity)));
    }

    [Fact]
    public void TheSummaryNamesWhyUnitsWereNotReused()
    {
        var (change, _) = Publish([[Unit("A")]], [], [Unit("B")], state =>
        {
            state.UnbuildableKinds[UnitQueryKind.ValueLayout] = 2;
            state.UnbuildableKinds[UnitQueryKind.ObjectLayout] = 1;
            state.ChangedKinds[UnitQueryKind.StringLayout] = 3;
            state.FailedRenumberings[UnitRenumberingFailure.Reordered] = 1;
            state.FailedRenumberings[UnitRenumberingFailure.Split] = 4;
            state.UnbuildableKeys["ValueLayout T (asked by M)"] = 0;
        });

        Assert.Contains("\nunbuildable: ValueLayout 2, ObjectLayout 1\nnot renumbered: Split 4, Reordered 1\nchanged: StringLayout 3\nValueLayout T (asked by M)\n",
            change.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutADirectoryNothingIsPublished()
    {
        using var state = new CompiledUnitState(null);

        UnitActorFixture.Publisher(state).Publish();

        Assert.Null(state.Change);
    }
}

// A method is restored from its unit when its input fingerprints the same, every query the
// unit recorded answers the same, and every symbol its body names exists; each miss is counted.
public sealed class CompiledUnitRestorerTests
{
    private static readonly UnitAnswer Hello = GivenAnswer.Of(1, 2);

    private static (CompiledUnitState State, ManagedMethodBody[] Methods) State(int count = 1)
    {
        var methods = Enumerable.Range(1, count).Select(index => UnitActorFixture.Method(0x06000000 + index)).ToArray();
        return (UnitActorFixture.State(methods), methods);
    }

    private static ManagedBodyEmission? Restore(CompiledUnitState state, ManagedMethodBody method, Replayer? replayer = null) =>
        new CompiledUnitRestorer(state, replayer ?? new Replayer(), UnitActorFixture.Renumberer, new UnitBodyRewriter()).Restore(
            UnitActorFixture.Name(method), "record", UnitActorFixture.Structured(method), UnitActorFixture.RootMap(method), null!);

    [Theory]
    [InlineData("")]
    [InlineData("env")]
    public void AUnitWhoseInputAndSymbolsHoldIsRestoredWithItsCallsRebound(string environment)
    {
        var (state, methods) = State();
        state.Symbols = UnitActorFixture.Symbols((9, "method:Callee"));
        var unit = UnitActorFixture.Unit(state, methods[0], UnitActorFixture.RootMap(methods[0]),
            relocations: [new(2, 1, WasmIndexSpace.Function, "method:Callee", false), new(4, 1, WasmIndexSpace.Type, "Type:3", false)],
            body: [0x00, 0x10, 0x00, 0x41, 0x00, 0x0B]) with
        {
            EnvironmentKey = environment,
            Parameters = [CliValueKind.I8],
            IsAggressiveInlining = true,
            BlockEmissionCounts = ImmutableDictionary<int, int>.Empty.Add(0, 2),
            CallSites = [7],
        };
        state.Store = UnitActorFixture.Store(unit);

        var restored = Restore(state, methods[0]);

        Assert.NotNull(restored);
        Assert.Equal(state.Store.Find(unit.Identity), restored.Unit);
        Assert.Equal([0x00, 0x10, 0x09, 0x41, 0x03, 0x0B], restored.Function.Body);
        Assert.Equal(("f", CliValueKind.I8, CliValueKind.I4, true), (restored.Function.Name, Assert.Single(restored.Function.Type.Parameters),
            restored.Function.Type.Result, restored.Function.IsAggressiveInlining));
        Assert.Equal((environment, "record", 2), (restored.EnvironmentKey, restored.Record.Identity,
            restored.Record.Emission.OriginalBlockEmissionCounts[0]));
        Assert.Equal([7], restored.Function.CallSites);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("input")]
    [InlineData("symbol")]
    [InlineData("corrupt")]
    public void AUnitThatIsMissingStaleOrDamagedIsNotRestored(string miss)
    {
        var (state, methods) = State();
        var unit = UnitActorFixture.Unit(state, methods[0], UnitActorFixture.RootMap(methods[0]),
            relocations: [new(2, 1, WasmIndexSpace.Function, "method:Callee", false)], body: [0x00, 0x10, 0x00, 0x0B]);
        state.Symbols = UnitActorFixture.Symbols((9, miss == "symbol" ? "method:Other" : "method:Callee"));
        state.Store = miss switch
        {
            "missing" => UnitStore.Empty,
            "input" => UnitActorFixture.Store(unit with { Input = new(9, 9) }),
            "corrupt" => UnitActorFixture.Corrupt(unit),
            _ => UnitActorFixture.Store(unit),
        };

        Assert.Null(Restore(state, methods[0]));
        Assert.Equal(miss switch
        {
            "missing" => (1, 0, 0, 0),
            "input" => (0, 1, 0, 0),
            "symbol" => (0, 0, 1, 0),
            _ => (0, 0, 0, 1),
        }, (state.MissingUnits, state.InputChanged, state.UnresolvedSymbols, state.CorruptUnits));
    }

    // The program gained types, so the unit's answers are the same but for their numbers: its code takes them, and its calls
    // are rebound beside them. The next method with the same answer does not ask again.
    [Fact]
    public void AUnitWhoseNumbersMovedIsRestoredWithTheNewOnes()
    {
        var (state, methods) = State(2);
        state.Symbols = UnitActorFixture.Symbols((300, "method:Callee"));
        state.Store = UnitActorFixture.Store([.. methods.Select(method => UnitActorFixture.Unit(state, method, UnitActorFixture.RootMap(method),
            queries: [new(UnitQueryKind.ObjectLayout, "T", GivenAnswer.Of(1, 1, Numbers.Type(5), Numbers.LastSubtype(5)))],
            relocations: [new(4, 1, WasmIndexSpace.Function, "method:Callee", false)],
            body: [0x00, 0x41, 0x05, 0x10, 0x00, 0x41, 0x05, 0x0B]) with
        {
            Numbers = new([new(2, 1, new(Numbers.Type(5))), new(6, 1, new(Numbers.LastSubtype(5)))], []),
        })]);
        var replayer = new Replayer(new UnitQueryAnswer(UnitQueryStatus.Answered, GivenAnswer.Of(1, 1, Numbers.Type(70), Numbers.LastSubtype(71))));

        foreach (var method in methods)
        {
            Assert.Equal([0x00, 0x41, 0xC6, 0x00, 0x10, 0xAC, 0x02, 0x41, 0xC7, 0x00, 0x0B], Restore(state, method, replayer)!.Function.Body);
        }
        Assert.Equal((2, 0), (state.Renumbered, state.ChangedAnswers));
    }

    // Its answers hold, but its code depends on what no longer does.
    [Fact]
    public void AUnitWhoseCodeCannotTakeTheNumbersIsNotRestored()
    {
        var (state, methods) = State();
        state.Store = UnitActorFixture.Store(UnitActorFixture.Unit(state, methods[0], UnitActorFixture.RootMap(methods[0]),
            queries: [new(UnitQueryKind.ObjectLayout, "T", GivenAnswer.Of(1, 1, Numbers.Type(5), Numbers.Type(6)))]) with
        {
            Numbers = new([], [[Numbers.Type(5), Numbers.Type(6)]]),
        });

        Assert.Null(Restore(state, methods[0], new Replayer(new UnitQueryAnswer(UnitQueryStatus.Answered, GivenAnswer.Of(1, 1, Numbers.Type(9), Numbers.Type(8))))));
        Assert.Equal((0, 1), (state.Renumbered, state.FailedRenumberings[UnitRenumberingFailure.Reordered]));
    }

    // A recorded query answered differently, not rebuilt or failing keeps the unit stale; a
    // query the method's own identities cannot rebuild is asked again with the program's.
    [Theory]
    [InlineData("same", true)]
    [InlineData("changed", false)]
    [InlineData("unbuildable", false)]
    [InlineData("built from the program", true)]
    [InlineData("failed", false)]
    public void EachRecordedQueryMustAnswerTheSame(string answer, bool restored)
    {
        var (state, methods) = State();
        state.Store = UnitActorFixture.Store(UnitActorFixture.Unit(state, methods[0], UnitActorFixture.RootMap(methods[0]),
            queries: [new(UnitQueryKind.StringLayout, "hello", Hello)]));
        if (answer == "built from the program") state.Program = new(() => UnitQueryArguments.Of(state.Inputs.Bodies.Values));
        var replayer = new Replayer(answer switch
        {
            "same" => [new(UnitQueryStatus.Answered, Hello)],
            "changed" => [new(UnitQueryStatus.Answered, GivenAnswer.Of(3, 4))],
            "failed" => [new(UnitQueryStatus.Failed, default)],
            _ => [new(UnitQueryStatus.Unbuildable, default), new(UnitQueryStatus.Answered, Hello)],
        });

        Assert.Equal(restored, Restore(state, methods[0], replayer) is not null);
        // The segment's query is checked once.
        Assert.Equal(restored, Restore(state, methods[0], new Replayer()) is not null);
        Assert.Equal(answer switch
        {
            "changed" => (1, 0, 0),
            "unbuildable" => (0, 1, 0),
            "failed" => (0, 0, 2),
            _ => (0, 0, 0),
        }, (state.ChangedKinds.GetValueOrDefault(UnitQueryKind.StringLayout),
            state.UnbuildableKinds.GetValueOrDefault(UnitQueryKind.StringLayout), state.ProviderFailures));
        Assert.Equal(restored ? 0 : 2, state.ChangedAnswers + state.UnbuildableQueries + state.ProviderFailures);
    }

    // The body asks what each of its calls names. One the last compile kept asks what it asked then.
    [Fact]
    public void ACallSiteOfABodyTheLastCompileKeptIsNotAskedAgain()
    {
        var (last, methods) = State();
        var name = UnitActorFixture.Name(methods[0]);
        var store = UnitActorFixture.Store(UnitActorFixture.Unit(last, methods[0], UnitActorFixture.RootMap(methods[0]),
            queries: [new(UnitQueryKind.ManagedCallSite, $"{name}@1", Hello)]));
        var state = new CompiledUnitState("units") { Inputs = UnitActorFixture.Inputs(store, UnitActorFixture.Unread(methods[0])) };
        state.Store = store;

        Assert.NotNull(Restore(state, methods[0], new Replayer()));
    }

    // The summary names a few of the queries that could not be rebuilt, with the method that asked.
    [Fact]
    public void AFewUnbuildableQueriesAreNamed()
    {
        var (state, methods) = State(9);
        state.Store = UnitActorFixture.Store([.. methods.Select((method, index) => UnitActorFixture.Unit(state, method,
            UnitActorFixture.RootMap(method), queries: [new(UnitQueryKind.StringLayout, $"text{index}", Hello)]))]);
        var replayer = new Replayer(Enumerable.Repeat(new UnitQueryAnswer(UnitQueryStatus.Unbuildable, default), 9).ToArray());

        foreach (var method in methods) Assert.Null(Restore(state, method, replayer));

        Assert.Equal(9, state.UnbuildableQueries);
        Assert.Equal(8, state.UnbuildableKeys.Count);
        Assert.Contains($"StringLayout text0 (asked by {UnitActorFixture.Name(methods[0])})", state.UnbuildableKeys.Keys);
    }

    [Fact]
    public void AnUnbuildableQueryOfAMethodWithoutAnInstanceNamesItsDefinition()
    {
        var (state, methods) = State();
        state.Store = UnitActorFixture.Store(UnitActorFixture.Unit(state, methods[0], UnitActorFixture.RootMap(methods[0]),
            queries: [new(UnitQueryKind.StringLayout, "hello", Hello)]));
        var structured = UnitActorFixture.Structured(methods[0]);
        structured = structured with { Header = structured.Header with { MethodInstance = null } };

        Assert.Null(new CompiledUnitRestorer(state, new Replayer(new UnitQueryAnswer(UnitQueryStatus.Unbuildable, default)),
            UnitActorFixture.Renumberer, new UnitBodyRewriter()).Restore(UnitActorFixture.Name(methods[0]), "record", structured,
            UnitActorFixture.RootMap(methods[0]), null!));

        Assert.Equal($"StringLayout hello (asked by {methods[0].Method.Definition.Key})", Assert.Single(state.UnbuildableKeys.Keys));
    }

    private sealed class Replayer(params UnitQueryAnswer[] answers) : IUnitQueryReplayer
    {
        private int _next;

        public UnitQueryAnswer Replay(UnitQueryKind kind, string key, UnitQueryArguments arguments,
            NetWasm.Compiler.Wasm.Emission.Planning.InstructionModuleTarget target) =>
            _next < answers.Length ? answers[_next++] : throw new InvalidOperationException("A checked query was asked again.");
    }
}

// A method whose unit kept its root map takes that map instead of analyzing, when the unit's
// input matches and every fact the analysis read still holds; under verification it is
// analyzed too and must match. Otherwise the analysis runs with what it reads recorded.
public sealed class UnitRootMapRecorderTests
{
    private static readonly EntityKey Callee = new(UnitActorFixture.Assembly, 0x06000002);

    private sealed record World(bool Allocates = true, Exception? LayoutFailure = null, Exception? SiteFailure = null);

    private static UnitRootMapRecorder Recorder(CompiledUnitState state, World world) => new(state,
        new Layouts(world.LayoutFailure), new Sites(world.SiteFailure),
        Lookups.Of(world.Allocates ? new HashSet<EntityKey> { Callee } : []), Lookups.Of(new HashSet<string> { "G<int>" }), new UnitTypeResolver(new NoFields()));

    // What a root-map analysis reads: a layout, a dispatch site and which callees allocate.
    private static Func<MethodRootMap> Analysis(UnitRootMapRecorder recorder, MethodRootMap map, List<string>? ran = null) => () =>
    {
        ran?.Add("analyzed");
        _ = recorder.Values.GetValueLayout(UnitActorFixture.Program);
        _ = recorder.DispatchCallSites.TryGetValue("site", out _);
        _ = recorder.AllocatingMethods.Contains(Callee);
        _ = recorder.AllocatingConstructedMethods.Contains("G<int>");
        return map;
    };

    // The last compile: the method analyzed, and its unit kept with the map and its facts.
    private static UnitStore Kept(ManagedMethodBody method, MethodRootMap map,
        Func<ImmutableArray<UnitDependency>, ImmutableArray<UnitDependency>>? facts = null, bool keepMap = true)
    {
        using var last = UnitActorFixture.State(method);
        var recorder = Recorder(last, new());
        recorder.Map(method, Analysis(recorder, map));
        var recorded = last.RootMapDependencies[UnitActorFixture.Name(method)];
        return UnitActorFixture.Store(UnitActorFixture.Unit(last, method, map) with
        {
            RootMap = keepMap ? UnitRootMapWriter.Write(map) : null,
            RootMapDependencies = facts?.Invoke(recorded) ?? recorded,
        });
    }

    [Fact]
    public void AMethodWithoutAUnitIsAnalyzedWithWhatItReadsRecorded()
    {
        var method = UnitActorFixture.Method();
        using var state = UnitActorFixture.State(method);
        var recorder = Recorder(state, new());
        var map = UnitActorFixture.RootMap(method);

        Assert.Same(map, recorder.Map(method, Analysis(recorder, map)));

        Assert.Equal([UnitQueryKind.ValueLayout, UnitQueryKind.DispatchCallSite, UnitQueryKind.AllocatingMethod,
            UnitQueryKind.AllocatingConstructedMethod], state.RootMapDependencies[UnitActorFixture.Name(method)].Select(fact => fact.Kind));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AKeptMapWhoseFactsHoldIsTaken(bool anchored)
    {
        var method = UnitActorFixture.Method();
        var map = UnitActorFixture.RootMap(method, anchor: anchored ? UnitActorFixture.Point : null);
        using var state = UnitActorFixture.State(method);
        state.Store = Kept(method, map);
        var ran = new List<string>();
        var recorder = Recorder(state, new());

        var taken = recorder.Map(method, Analysis(recorder, map, ran));

        Assert.Empty(ran);
        Assert.Equal(UnitFingerprintOf(map), UnitFingerprintOf(taken));
        Assert.Equal(1, state.RestoredRootMaps);
        Assert.Equal(state.Store.Find(UnitActorFixture.Name(method)), state.RootMapSources[UnitActorFixture.Name(method)]);
    }

    // A body the last compile kept does not say what it names, so its map's names are the program's. Without them it is
    // analyzed.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheMapOfABodyTheLastCompileKeptNamesWhatTheProgramDoes(bool named)
    {
        var method = UnitActorFixture.Method();
        var other = CliTypeIdentity.Named(UnitActorFixture.Assembly, "Tests", "Other", isValueType: false);
        var map = UnitActorFixture.RootMap(method, anchor: other);
        var store = Kept(method, map);
        var kept = UnitActorFixture.Unread(method);
        using var state = new CompiledUnitState("units") { Inputs = UnitActorFixture.Inputs(store, kept) };
        state.Store = store;
        if (named)
        {
            state.Program = new(() => UnitQueryArguments.Over(new(new Dictionary<string, CliTypeIdentity> { [other.CanonicalName] = other },
                new Dictionary<string, FieldInstanceModel>(), new Dictionary<string, MethodInstanceModel>())));
        }
        var ran = new List<string>();
        var recorder = Recorder(state, new());

        Assert.Equal(UnitFingerprintOf(map), UnitFingerprintOf(recorder.Map(kept, Analysis(recorder, map, ran))));

        Assert.Equal(named, ran.Count == 0);
    }

    // Each way a kept map cannot be taken: the method is analyzed instead.
    [Theory]
    [InlineData("no map")]
    [InlineData("anchor type")]
    [InlineData("changed")]
    [InlineData("layout fails")]
    [InlineData("site fails")]
    [InlineData("type key")]
    [InlineData("method key")]
    [InlineData("other kind")]
    [InlineData("unrecorded key")]
    [InlineData("corrupt")]
    public void AKeptMapThatCannotBeTakenIsAnalyzedAgain(string reason)
    {
        var method = UnitActorFixture.Method();
        var other = CliTypeIdentity.Named(UnitActorFixture.Assembly, "Tests", "Other", isValueType: false);
        var map = UnitActorFixture.RootMap(method, anchor: reason == "anchor type" ? other : null);
        using var state = UnitActorFixture.State(method);
        static Func<ImmutableArray<UnitDependency>, ImmutableArray<UnitDependency>> Fact(UnitQueryKind kind, string key) =>
            recorded => [.. recorded, new(kind, key, GivenAnswer.Of(1, 1))];
        state.Store = reason switch
        {
            "no map" => Kept(method, map, keepMap: false),
            "type key" => Kept(method, map, Fact(UnitQueryKind.ValueLayout, "no-such-type")),
            "method key" => Kept(method, map, Fact(UnitQueryKind.AllocatingMethod, "not-a-definition")),
            "other kind" => Kept(method, map, Fact(UnitQueryKind.StringLayout, "hello")),
            // A key that names the definition, but not as recording names it.
            "unrecorded key" => Kept(method, map, Fact(UnitQueryKind.AllocatingMethod, "UnitActors:0x6000002")),
            "corrupt" => UnitActorFixture.Corrupt(UnitActorFixture.Unit(state, method, map) with { RootMap = UnitRootMapWriter.Write(map) }),
            _ => Kept(method, map),
        };
        var world = reason switch
        {
            "changed" => new World(Allocates: false),
            "layout fails" => new World(LayoutFailure: new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata, "broken"))),
            "site fails" => new World(SiteFailure: new KeyNotFoundException("site")),
            _ => new World(),
        };
        var ran = new List<string>();
        var recorder = Recorder(state, world);

        recorder.Map(method, reason.EndsWith("fails", StringComparison.Ordinal)
            ? () => { ran.Add("analyzed"); return map; }
        : Analysis(recorder, map, ran));

        Assert.Equal(["analyzed"], ran);
        Assert.Equal(0, state.RestoredRootMaps);
    }

    // Verification analyses a method whose map is taken: the two must be the same.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnderVerificationATakenMapMustBeTheAnalyzedOne(bool same)
    {
        var method = UnitActorFixture.Method();
        var map = UnitActorFixture.RootMap(method);
        using var state = new CompiledUnitState("units")
        {
            Verifies = true,
            Inputs = UnitActorFixture.Inputs(method),
        };
        state.Store = Kept(method, map);
        var recorder = Recorder(state, new());
        var analyzed = same ? map : UnitActorFixture.RootMap(method, safepoint: 2);

        if (same)
        {
            Assert.Equal(UnitFingerprintOf(map), UnitFingerprintOf(recorder.Map(method, Analysis(recorder, analyzed))));
        }
        else
        {
            var failure = Assert.Throws<InvalidOperationException>(() => recorder.Map(method, Analysis(recorder, analyzed)));
            Assert.Equal($"The compiled unit of {UnitActorFixture.Name(method)} restored a root map that differs from analysis.",
                failure.Message);
        }
    }

    [Fact]
    public void ItNeedsItsStateAndFieldDefinitions()
    {
        Assert.Throws<ArgumentNullException>(() => new UnitRootMapRecorder(null!, new Layouts(null), new Sites(null), Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()), new UnitTypeResolver(new NoFields())));
        Assert.Throws<ArgumentNullException>(() => new UnitRootMapRecorder(UnitActorFixture.State(), new Layouts(null), new Sites(null),
            Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(new HashSet<string>()), null!));
    }

    private static UnitFingerprint UnitFingerprintOf(MethodRootMap map)
    {
        var fingerprint = new UnitFingerprintBuilder();
        fingerprint.Add(map);
        return fingerprint.Finish();
    }

    private sealed class Layouts(Exception? failure) : IValueLayoutProvider
    {
        public ValueLayout GetValueLayout(CliTypeIdentity type) => failure is null ? new(type, 8, 4, [0]) : throw failure;
    }

    // The analysis asks a site by key alone.
    private sealed class Sites(Exception? failure) : IEntryLookup<string, DispatchCallSiteModel>
    {
        public bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out DispatchCallSiteModel value)
        {
            value = null;
            return failure is null ? false : throw failure;
        }
    }

    private sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
    }
}
