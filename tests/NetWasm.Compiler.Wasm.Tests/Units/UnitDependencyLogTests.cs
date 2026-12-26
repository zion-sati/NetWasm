// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO.Hashing;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitDependencyLogTests
{
    private static readonly CliTypeIdentity Point = CliTypeIdentity.Named(
        new AssemblyIdentity("Program"), "", "Point", isValueType: false);
    private static readonly CliTypeIdentity Missing = CliTypeIdentity.Named(
        new AssemblyIdentity("Program"), "", "Missing", isValueType: false);

    // Emission asks some queries in the order of a hash-ordered collection, which differs between processes; the
    // method's list must not.
    [Fact]
    public void AMethodsQueriesComeInOneOrderWhateverTheOrderTheyWereAskedIn()
    {
        var log = new UnitDependencyLog();
        var layouts = new RecordingTypeLayoutProvider(new FixedLayouts(), log);
        var other = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Other", isValueType: false);

        log.Begin();
        _ = layouts.StringTypeId;
        _ = layouts.GetObjectLayout(Point);
        _ = layouts.GetObjectLayout(other);
        Assert.False(layouts.GetObjectLayout(Missing, out _));
        var asked = log.End();
        log.Begin();
        Assert.False(layouts.GetObjectLayout(Missing, out _));
        _ = layouts.GetObjectLayout(other);
        _ = layouts.GetObjectLayout(Point);
        _ = layouts.StringTypeId;
        var reversed = log.End();

        Assert.Equal(asked.Select(dependency => (dependency.Kind, dependency.Key)),
            reversed.Select(dependency => (dependency.Kind, dependency.Key)));
        // By kind first; within a kind by the key's XXH3, which is the same in every process.
        Assert.Equal(asked.Select(dependency => dependency.Kind).Order(), asked.Select(dependency => dependency.Kind));
        Assert.Equal(
            new[] { other.CanonicalName, Point.CanonicalName }
                .OrderBy(key => XxHash3.HashToUInt64(MemoryMarshal.AsBytes(key.AsSpan()))),
            asked.Where(dependency => dependency.Kind == UnitQueryKind.ObjectLayout).Select(dependency => dependency.Key));
    }

    [Fact]
    public void AMethodsQueriesAreRecordedOnceWithTheirAnswers()
    {
        var log = new UnitDependencyLog();
        var layouts = new RecordingTypeLayoutProvider(new FixedLayouts(), log);

        _ = layouts.StringTypeId;
        log.Begin();
        _ = layouts.GetObjectLayout(Point);
        _ = layouts.GetObjectLayout(Point);
        Assert.False(layouts.GetObjectLayout(Missing, out _));
        _ = layouts.GetObjectLayout(new EntityKey(new AssemblyIdentity("Program"), 0x02000002));
        _ = layouts.StringTypeId;
        var dependencies = log.End();

        Assert.Equal(
            [
                (UnitQueryKind.ObjectLayout, Point.CanonicalName),
                (UnitQueryKind.ObjectLayoutLookup, Missing.CanonicalName),
                (UnitQueryKind.ObjectLayoutOfDefinition, "Program:0x02000002"),
                (UnitQueryKind.StringTypeId, ""),
            ],
            dependencies.Select(dependency => (dependency.Kind, dependency.Key)).Order());
        Assert.Throws<InvalidOperationException>(() => log.End());
    }

    // Each method's answers are its own, in the one order, whether it asks more or fewer queries than the method before.
    [Fact]
    public void EachMethodEndsWithItsOwnAnswersWhateverTheMethodBeforeAsked()
    {
        var log = new UnitDependencyLog();
        foreach (var count in new[] { 3, 1, 5, 2 })
        {
            log.Begin();
            var keys = Enumerable.Range(0, count).Select(index => $"{count}:{index}").ToArray();
            foreach (var key in keys.Reverse()) log.Record(UnitQueryKind.ObjectLayout, key, GivenAnswer.Of(1, (ulong)count));
            var answers = log.End();

            Assert.Equal(
                keys.OrderBy(key => XxHash3.HashToUInt64(MemoryMarshal.AsBytes(key.AsSpan()))),
                answers.Select(answer => answer.Key));
            Assert.All(answers, answer => Assert.Equal(GivenAnswer.Of(1, (ulong)count), answer.Answer));
        }
    }

    // A type's layout is asked of the provider once; every method that asks records it, with the same answer.
    [Fact]
    public void ATypesLayoutIsAskedOnceAndRecordedForEveryMethodThatAsks()
    {
        var log = new UnitDependencyLog();
        var inner = new CountingLayouts();
        var layouts = new RecordingTypeLayoutProvider(inner, log);

        log.Begin();
        var first = layouts.GetObjectLayout(Point);
        Assert.True(layouts.GetObjectLayout(Point, out var found));
        Assert.False(layouts.GetObjectLayout(Missing, out _));
        var firstAnswers = log.End();
        log.Begin();
        var second = layouts.GetObjectLayout(Point);
        Assert.True(layouts.GetObjectLayout(Point, out var foundAgain));
        Assert.False(layouts.GetObjectLayout(Missing, out _));
        var secondAnswers = log.End();

        Assert.Equal(first, second);
        Assert.Equal(found, foundAgain);
        Assert.Equal(new ObjectLayout(9, 16, []) { LastSubtypeId = Numbers.LastSubtype(9) }.TypeId, found.TypeId);
        Assert.Equal(firstAnswers.Select(answer => (answer.Kind, answer.Key, answer.Answer)),
            secondAnswers.Select(answer => (answer.Kind, answer.Key, answer.Answer)));
        Assert.Equal(3, secondAnswers.Length);
        Assert.Equal(1, inner.Layouts);
        Assert.Equal(2, inner.Lookups);
        // Every method records the one box of each answer, and it holds the answer.
        foreach (var (before, after) in firstAnswers.Zip(secondAnswers)) Assert.Same(before.Value, after.Value);
        Assert.Equal(first, Assert.IsType<ObjectLayout>(
            secondAnswers.Single(answer => answer.Kind == UnitQueryKind.ObjectLayout).Value));
        Assert.Equal(new UnitLookup<ObjectLayout>(true, found), Assert.IsType<UnitLookup<ObjectLayout>>(
            secondAnswers.Single(answer => answer.Kind == UnitQueryKind.ObjectLayoutLookup && answer.Key == Point.CanonicalName).Value));
    }

    [Fact]
    public void OneQueryAnsweredTwoWaysWithinAMethodIsAnError()
    {
        var log = new UnitDependencyLog();
        log.Begin();
        log.Record(UnitQueryKind.StringTypeId, "", GivenAnswer.Of(1, 1));

        Assert.Throws<InvalidOperationException>(() =>
            log.Record(UnitQueryKind.StringTypeId, "", GivenAnswer.Of(2, 2)));
    }

    [Fact]
    public void StaticDataLookupsAreRecordedByValue()
    {
        var log = new UnitDependencyLog();
        var data = new RecordingStaticDataLayout(new FixedStaticData(), log);

        log.Begin();
        _ = data.GetStringLayout("hello");
        Assert.True(data.TypeObjectAddresses.TryGetValue("Program::Point", out var address));
        Assert.Equal(128, address.Value);
        Assert.False(data.TypeObjectAddresses.TryGetValue("Program::Missing", out _));
        _ = data.DataSegments;
        _ = data.DataSegments;
        var dependencies = log.End();

        Assert.Equal(
            [
                (UnitQueryKind.StringLayout, "hello"),
                (UnitQueryKind.DataSegments, ""),
                (UnitQueryKind.TypeObjectAddress, "Program::Missing"),
                (UnitQueryKind.TypeObjectAddress, "Program::Point"),
            ],
            dependencies.Select(dependency => (dependency.Kind, dependency.Key)).Order());
    }

    [Fact]
    public void ALookupViewRecordsEachKeyLookedUpAndWhatItFound()
    {
        var log = new UnitDependencyLog();
        var effects = new Dictionary<string, ManagedByRefMethodEffects>
        {
            ["Callee"] = new([0], [], []),
        };
        var view = new RecordingLookup<string, ManagedByRefMethodEffects>(Lookups.Of(effects), log,
            UnitQueryKind.ByRefEffects, key => key, static (ref answer, value) => answer.Add(value));

        log.Begin();
        Assert.True(view.TryGetValue("Callee", out var callee));
        Assert.False(view.TryGetValue("Other", out _));
        var dependencies = log.End();

        Assert.Same(effects["Callee"], callee);
        Assert.Equal(["Callee", "Other"], dependencies.Select(dependency => dependency.Key).Order());
    }

    private sealed class FixedStaticData : IStaticDataLayout
    {
        public StringLayout GetStringLayout(string value) => new(64, value.Length, 12);
        public int StaticDataEnd => 256;
        public int StaticRootTableAddress => 0;
        public System.Collections.Immutable.ImmutableArray<DataSegment> DataSegments => [new(16, [1, 2])];
        public IEntryLookup<string, ProgramNumber> TypeObjectAddresses =>
            Lookups.Of(new Dictionary<string, ProgramNumber> { ["Program::Point"] = new(ProgramNumberKind.TypeObject, 128) });
    }

    // Finds Point only, and counts what it is asked.
    private sealed class CountingLayouts : ITypeLayoutProvider
    {
        public int Layouts { get; private set; }
        public int Lookups { get; private set; }
        public ProgramNumber StringTypeId => new(ProgramNumberKind.Type, 2);
        public ProgramNumber TypeTypeId => new(ProgramNumberKind.Type, 3);

        public ObjectLayout GetObjectLayout(CliTypeIdentity type)
        {
            Layouts++;
            return new(9, 16, []) { LastSubtypeId = Numbers.LastSubtype(9) };
        }

        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout)
        {
            Lookups++;
            layout = type == Point ? new(9, 16, []) { LastSubtypeId = Numbers.LastSubtype(9) } : default;
            return type == Point;
        }

        public ObjectLayout GetObjectLayout(EntityKey type) => new(10, 24, [8]);
    }

    private sealed class FixedLayouts : ITypeLayoutProvider
    {
        public ProgramNumber StringTypeId => new(ProgramNumberKind.Type, 2);
        public ProgramNumber TypeTypeId => new(ProgramNumberKind.Type, 3);
        public ObjectLayout GetObjectLayout(CliTypeIdentity type) => new(9, 16, []);
        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout)
        {
            layout = default;
            return false;
        }
        public ObjectLayout GetObjectLayout(EntityKey type) => new(10, 24, [8]);
    }
}
