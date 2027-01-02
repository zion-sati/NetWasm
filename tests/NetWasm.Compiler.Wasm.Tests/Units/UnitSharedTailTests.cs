// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// Sites whose answers end in the same matching types or targets store that tail once in a segment,
// and each answer reads back as it was encoded (issue 229).
public sealed class UnitSharedTailTests
{
    private static readonly ImmutableArray<CliTypeIdentity> Matching = [.. Enumerable.Range(0, 24).Select(static index =>
        CliTypeIdentity.Named(new AssemblyIdentity("Program"), "Shapes", $"Shape{index:D2}", isValueType: false))];

    [Fact]
    public void SitesEndingInOneTailStoreItOnceAndReadBackAsEncoded()
    {
        var (bytes, first, second) = Written();
        var encoded = Encode(first);
        var tail = encoded.AsSpan(UnitAnswerCodec.TailStart(first.Kind, encoded));

        Assert.Equal(1, Occurrences(bytes, tail));
        using var segment = UnitSegmentReader.Read(1, new PinnedUnitSegmentMemory(Pinned(bytes)))!;
        Assert.Equal(encoded, segment.Query(0).Value.ToArray());
        Assert.Equal(Encode(second), segment.Query(1).Value.ToArray());
        Assert.NotEqual(encoded, Encode(second));
    }

    // A compile's answers of one list hold it once however many sites end in it; one read from a segment has its own copy,
    // which the segment still stores once with the others.
    [Fact]
    public void AListIsHeldOnceAndStoredOnceAlsoWithAnswersFromAnotherSegment()
    {
        var sites = new[] { Site(4), Site(12), Site(20), Site(28) };
        var answers = sites.Select(static site => UnitAnswerCodec.Encode(site.Kind, site.Key, site.Value)!.Value).ToArray();
        var kept = sites.Select(static site => site with { Value = new UnitEncodedValue(Encode(site), []) }).ToArray();
        var writer = new UnitSegmentWriter();
        foreach (var site in new[] { kept[0], sites[1], kept[2], sites[3] }) Assert.True(writer.Add(Unit($"Program::{site.Key}", site)));
        using var stream = new MemoryStream();
        writer.WriteTo(stream);

        Assert.All(answers, answer => Assert.True(answer.SharesTail && answer.Tail.Equals(answers[0].Tail) && !answer.Tail.IsEmpty));
        var again = UnitAnswerCodec.Encode(kept[0].Kind, kept[0].Key, kept[0].Value)!.Value;
        Assert.False(again.SharesTail);
        Assert.Equal(answers[0].Head.ToArray(), again.Head.ToArray());
        Assert.Equal(answers[0].Tail.ToArray(), again.Tail.ToArray());
        Assert.Equal(1, Occurrences(stream.ToArray(), answers[0].Tail.Span));
        using var segment = UnitSegmentReader.Read(1, new PinnedUnitSegmentMemory(Pinned(stream.ToArray())))!;
        Assert.All(Enumerable.Range(0, 4), index => Assert.Equal(Encode(sites[index]), segment.Query(index).Value.ToArray()));
    }

    // An encoded answer without a list stays whole, as does one whose list would start past its end.
    [Theory]
    [InlineData((int)UnitQueryKind.StringTypeId, new byte[] { 6, 7, 0, 0, 0 })]
    [InlineData((int)UnitQueryKind.TypeTestSite, new byte[] { 6, 0, 0, 0, 0, 0 })]
    [InlineData((int)UnitQueryKind.TypeTestSite, new byte[] { 6, 5, 0, 0, 0 })]
    public void AnEncodedAnswerWithoutAListStaysWhole(int kind, byte[] bytes)
    {
        var answer = UnitAnswerCodec.Encode((UnitQueryKind)kind, "Program::Run@00000004", new UnitEncodedValue(bytes, []))!.Value;

        Assert.Equal(bytes, answer.Head.ToArray());
        Assert.True(answer.Tail.IsEmpty);
    }

    // Sites that test different targets against one matching-types array (a nullable target and its underlying type)
    // each end in what a writer writes for the array after their own target, whichever was encoded first, and read
    // back as they were. The first target is among the matching types, so its tail refers back to it.
    [Fact]
    public void ATailIsWhatTheMatchingTypesEncodeToAfterTheSitesOwnTarget()
    {
        var shared = ImmutableArray.Create(Matching.AsSpan(0, 8));
        var outside = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "Shapes", "Outside", isValueType: false);
        foreach (var target in new[] { shared[3], outside, shared[3], outside })
        {
            var site = new TypeTestSiteModel("Program::Run", 4, target, shared);
            var encoded = WholeUnitAnswers.Encode(UnitQueryKind.TypeTestSite, site.Key,
                new UnitLookup<TypeTestSiteModel>(true, site))!;
            var alone = UnitModelWriter.Rent();
            alone.Type(target);
            var start = alone.Length;
            alone.Types(shared);
            var expected = alone.WrittenFrom(start).ToArray();
            UnitModelWriter.Return(alone);
            Assert.Equal(expected, encoded[UnitAnswerCodec.TailStart(UnitQueryKind.TypeTestSite, encoded)..]);
            var decoded = (UnitLookup<TypeTestSiteModel>)UnitAnswerCodec.Decode(
                UnitQueryKind.TypeTestSite, site.Key, encoded, null!, null!);
            Assert.Equal(target, decoded.Value!.TargetType);
            Assert.Equal(shared, decoded.Value.MatchingTypes);
        }
    }

    // Two targets of one name, an instantiation over an enum with and without its storage type (an enum a TypeRef names
    // lacks it), write different bytes: each site's tail is still what the matching types encode to after
    // its own target, whichever was encoded first, so a segment's bytes do not depend on the order sites are encoded in.
    [Fact]
    public void TargetsWrittenDifferentlyKeepTheirOwnTailInEitherOrder()
    {
        var program = new AssemblyIdentity("Program");
        var color = CliTypeIdentity.Named(program, "Shapes", "Color", isValueType: true);
        var stored = color.WithStackStorageType(CliTypeIdentity.Primitive("Int32", CliValueKind.I4));
        var holder = CliTypeIdentity.Named(program, "Shapes", "Holder`1", isValueType: false);
        var bare = CliTypeIdentity.GenericInstantiation(holder, [color]);
        var full = CliTypeIdentity.GenericInstantiation(holder, [stored]);
        Assert.Equal(bare, full);
        Assert.NotEqual(bare, full, UnitTypeComparer.Instance);
        var pair = CliTypeIdentity.Named(program, "Shapes", "Pair`2", isValueType: false);
        foreach (var order in new[] { new[] { bare, full }, [full, bare] })
        {
            // A new array for each order, so the codec has encoded neither target against it yet.
            ImmutableArray<CliTypeIdentity> matching = [CliTypeIdentity.GenericInstantiation(pair, [Matching[0], stored])];
            foreach (var target in order)
            {
                var site = new TypeTestSiteModel("Program::Run", 4, target, matching);
                var encoded = WholeUnitAnswers.Encode(UnitQueryKind.TypeTestSite, site.Key,
                    new UnitLookup<TypeTestSiteModel>(true, site))!;
                var alone = UnitModelWriter.Rent();
                alone.Type(target);
                var start = alone.Length;
                alone.Types(matching);
                var expected = alone.WrittenFrom(start).ToArray();
                UnitModelWriter.Return(alone);
                Assert.Equal(expected, encoded[UnitAnswerCodec.TailStart(UnitQueryKind.TypeTestSite, encoded)..]);
                var decoded = (UnitLookup<TypeTestSiteModel>)UnitAnswerCodec.Decode(
                    UnitQueryKind.TypeTestSite, site.Key, encoded, null!, null!);
                Assert.Equal(stored.StackKind, decoded.Value!.MatchingTypes[0].TypeArguments[1].StackKind);
            }
        }
    }

    // A site without matching types (not an empty list) is a broken model, not an empty answer.
    [Fact]
    public void ASiteWithoutMatchingTypesIsRefused()
    {
        var site = new TypeTestSiteModel("Program::Run", 4, Matching[0], default);
        Assert.Throws<ArgumentException>(() => WholeUnitAnswers.Encode(UnitQueryKind.TypeTestSite, site.Key,
            new UnitLookup<TypeTestSiteModel>(true, site)));
    }

    // Dispatch sites whose declarations differ (one declared on a type its targets name, one not) but share one target
    // array each end in what a writer writes for the targets after their own declaration, whichever was encoded first.
    [Fact]
    public void ADispatchTailIsWhatTheTargetsEncodeToAfterTheSitesOwnDeclaration()
    {
        var onProgram = UnitActorFixture.Method().Method;
        var onPoint = new MethodInstanceModel(onProgram.Definition, UnitActorFixture.Point, [], onProgram.Signature);
        ImmutableArray<DispatchTargetModel> targets =
            [new(UnitActorFixture.Program, onProgram), new(Matching[1], onProgram), new(UnitActorFixture.Point, onPoint)];
        foreach (var declaration in new[] { onProgram, onPoint, onProgram, onPoint })
        {
            var site = new DispatchCallSiteModel("Program::Run", 4, declaration, targets);
            var encoded = WholeUnitAnswers.Encode(UnitQueryKind.DispatchCallSite, $"Program::Run@{4:x8}",
                new UnitLookup<DispatchCallSiteModel>(true, site))!;
            var alone = UnitModelWriter.Rent();
            alone.Method(declaration);
            var start = alone.Length;
            alone.Int(targets.Length);
            foreach (var target in targets)
            {
                alone.Type(target.ReceiverType);
                alone.Method(target.Method);
            }
            var expected = alone.WrittenFrom(start).ToArray();
            UnitModelWriter.Return(alone);
            Assert.Equal(expected, encoded[UnitAnswerCodec.TailStart(UnitQueryKind.DispatchCallSite, encoded)..]);
        }
    }

    // A dispatch site without targets (not an empty list) is a broken model, not an empty answer.
    [Fact]
    public void ADispatchSiteWithoutTargetsIsRefused()
    {
        var site = new DispatchCallSiteModel("Program::Run", 4, UnitActorFixture.Method().Method, default);
        Assert.Throws<ArgumentException>(() => WholeUnitAnswers.Encode(UnitQueryKind.DispatchCallSite,
            $"Program::Run@{4:x8}", new UnitLookup<DispatchCallSiteModel>(true, site)));
    }

    // A site adds its shared list's own fingerprint, the list's length and members added one by one, whether the list
    // was fingerprinted before (the same array again) or is now, for type test sites and dispatch sites alike; two
    // lists that differ give two site fingerprints.
    [Fact]
    public void ASitesFingerprintAddsItsListsFingerprint()
    {
        var method = UnitActorFixture.Method().Method;
        ImmutableArray<DispatchTargetModel> targets = [.. Matching.Select(type => new DispatchTargetModel(type, method))];
        // One name longer than the builder's stage goes past it in one write.
        ImmutableArray<CliTypeIdentity> withLongName = [.. Matching, CliTypeIdentity.Named(
            new AssemblyIdentity("Program"), "Shapes", new string('L', 300), isValueType: false)];
        var prints = new HashSet<UnitFingerprint>();
        foreach (var (target, matching) in new[] { (Matching[2], Matching), (Matching[5], Matching), (Matching[2], withLongName) })
        {
            var site = new TypeTestSiteModel("Program::Run", 4, target, matching);
            var shared = new UnitFingerprintBuilder();
            shared.Add(site);
            var list = new UnitFingerprintBuilder();
            list.Add(matching.Length);
            foreach (var type in matching) list.Add(type);
            var listPrint = list.Finish();
            var alone = new UnitFingerprintBuilder();
            alone.Add(site.Caller);
            alone.Add(site.IlOffset);
            alone.Add(site.TargetType);
            alone.Add((long)listPrint.First);
            alone.Add((long)listPrint.Second);
            Assert.Equal(alone.Finish(), shared.Finish());
            Assert.True(prints.Add(shared.Finish()));
        }
        foreach (var offset in new[] { 4, 8, 4 })
        {
            var site = new DispatchCallSiteModel("Program::Run", offset, method, targets);
            var shared = new UnitFingerprintBuilder();
            shared.Add(site);
            var list = new UnitFingerprintBuilder();
            list.Add(targets.Length);
            foreach (var target in targets)
            {
                list.Add(target.ReceiverType);
                list.Add(target.Method.CanonicalName);
            }
            var listPrint = list.Finish();
            var alone = new UnitFingerprintBuilder();
            alone.Add(site.Caller);
            alone.Add(site.IlOffset);
            alone.Add(site.Declaration.CanonicalName);
            alone.Add(site.SharesObjectDispatch);
            alone.Add(site.PreciseTargets);
            alone.Add(site.OpenReceivers);
            alone.Add((long)listPrint.First);
            alone.Add((long)listPrint.Second);
            alone.Add(-1);
            Assert.Equal(alone.Finish(), shared.Finish());
        }
        Assert.Throws<ArgumentException>(() => new UnitFingerprintBuilder().Add(new TypeTestSiteModel("Program::Run", 4, Matching[0], default)));
        Assert.Throws<ArgumentException>(() => new UnitFingerprintBuilder().Add(new DispatchCallSiteModel("Program::Run", 4, method, default)));
    }

    // A tail is looked up by its bytes in place, and the held copy is what was asked for.
    [Fact]
    public void TailsCompareByTheirBytesHeldOrInPlace()
    {
        var comparer = UnitTailComparer.Instance;
        byte[] held = [1, 2, 3];
        ReadOnlySpan<byte> same = [9, 1, 2, 3];

        Assert.True(comparer.Equals(same[1..], held));
        Assert.False(comparer.Equals(same, held));
        Assert.Equal(comparer.GetHashCode(held), comparer.GetHashCode(same[1..]));
        Assert.True(comparer.Equals(held, comparer.Create(same[1..])));
        Assert.NotSame(held, comparer.Create(held));
        Assert.False(comparer.Equals(held, [1, 2]));
    }

    // A shared answer's head ends in its tail's reference; one too short to hold it is corrupt.
    [Fact]
    public void ASharedAnswerTooShortForItsReferenceIsCorrupt()
    {
        var (bytes, _, _) = Written();
        var row = (int)BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(48));
        var value = BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(row + 32));
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(row + 32), (value & 0xFFFFFFFFL) | (4L << 32));

        using var segment = UnitSegmentReader.Read(1, new PinnedUnitSegmentMemory(Pinned(bytes)))!;
        Assert.Throws<InvalidDataException>(() => segment.Query(0));
    }

    private static (byte[] Bytes, UnitDependency First, UnitDependency Second) Written()
    {
        var (first, second) = (Site(4), Site(12));
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit("Program::A", first)));
        Assert.True(writer.Add(Unit("Program::B", second)));
        using var stream = new MemoryStream();
        writer.WriteTo(stream);
        return (stream.ToArray(), first, second);
    }

    private static UnitDependency Site(int offset) =>
        new(UnitQueryKind.TypeTestSite, $"Program::Run@{offset:x8}", GivenAnswer.Of(7, (ulong)offset))
        {
            Value = new UnitLookup<TypeTestSiteModel>(true, new("Program::Run", offset, Matching[0], Matching)),
        };

    private static CompiledUnit Unit(string identity, UnitDependency site) =>
        new(identity, new(1, 2), [site], [0x00, 0x0B], [], 1) { FunctionName = identity };

    private static byte[] Encode(UnitDependency site) => WholeUnitAnswers.Encode(site.Kind, site.Key, site.Value)!;

    private static int Occurrences(byte[] bytes, ReadOnlySpan<byte> part)
    {
        var count = 0;
        for (var at = bytes.AsSpan().IndexOf(part); at >= 0;)
        {
            count++;
            var next = bytes.AsSpan(at + 1).IndexOf(part);
            at = next < 0 ? -1 : at + 1 + next;
        }
        return count;
    }

    private static byte[] Pinned(byte[] bytes)
    {
        var pinned = GC.AllocateUninitializedArray<byte>(bytes.Length, pinned: true);
        bytes.CopyTo(pinned, 0);
        return pinned;
    }
}
