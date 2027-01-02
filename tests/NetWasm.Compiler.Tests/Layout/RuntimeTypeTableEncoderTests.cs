// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class RuntimeTypeTableEncoderTests
{
    private const uint ValueTypeFlag = 1;
    private const uint InterfaceFlag = 1 << 2;
    private const uint SealedFlag = 1 << 11;
    private const uint ClassFlag = 1 << 10;

    [Fact]
    public void EveryFieldReadsBackAsTheRuntimeAndCoreLibReadIt()
    {
        RuntimeTypeTableEntry[] entries =
        [
            Entry(1, ClassFlag, 8, [], 0, [1]),
            Entry(2, ClassFlag | (18u << 24), 16, [8], 1, [1, 2]) with { HasFinalizer = true },
            Entry(3, ValueTypeFlag | (9u << 24), 16, [], 1, [3]) with
            {
                Value = new RuntimeValueLayout(4, 8, []),
            },
            Entry(4, ValueTypeFlag, 24, [8, 16], 1, [4]) with
            {
                Value = new RuntimeValueLayout(16, 8, [0, 8]),
                RelatedTypeId = 2,
                GenericArgumentTypeIds = [3, 2],
            },
            Entry(5, InterfaceFlag, 0, [], 0, [5]),
        ];

        var reader = Read(entries, generic: true, declaring: true);

        Assert.Equal((uint)RuntimeTypeTableEncoder.Format, reader.Header(0));
        Assert.Equal(6, reader.Capacity);
        Assert.Equal(0u, reader.FlagWord(0));
        Assert.Equal(ClassFlag | (18u << 24) | RuntimeTypeTableEncoder.FinalizerFlag | RuntimeTypeTableEncoder.RegisteredFlag,
            reader.FlagWord(2));
        Assert.Equal(ValueTypeFlag | RuntimeTypeTableEncoder.ValueLayoutFlag | RuntimeTypeTableEncoder.RegisteredFlag,
            reader.FlagWord(4));
        AssertLayout(reader.Layout(2), 16, [false, true], 0, 0, []);
        AssertLayout(reader.Layout(3), 16, [], 4, 8, []);
        AssertLayout(reader.Layout(4), 24, [false, true, true], 16, 8, [true, true]);
        var (bases, _) = reader.DecodeRegistry();
        Assert.Equal([0, 0, 1, 1, 1, 0], bases);
        Assert.Equal([3, 2], reader.GenericArguments(4)!);
        Assert.Null(reader.GenericArguments(2));
        Assert.Equal(2, reader.RelatedType(4));
        Assert.Equal(0, reader.RelatedType(3));
    }

    // A cast walks the base chain and each level's list; the table keeps only what that walk would
    // not otherwise find, so every pair answers as it did with the full lists.
    [Fact]
    public void AssignabilityAnswersAsTheFullListsDid()
    {
        // 1 object; 2 IFoo; 3 IBar : IFoo; 4 Base : IBar; 5 Derived : Base, IBaz(6); 7 Leaf : Derived.
        var full = new Dictionary<int, (int Base, int[] Assignable)>
        {
            [1] = (0, [1]),
            [2] = (0, [2]),
            [3] = (0, [2, 3]),
            [4] = (1, [1, 2, 3, 4]),
            [5] = (4, [1, 2, 3, 4, 5, 6]),
            [6] = (0, [6]),
            [7] = (5, [1, 2, 3, 4, 5, 6, 7]),
        };
        var entries = full.Select(pair => Entry(pair.Key,
            pair.Key is 2 or 3 or 6 ? InterfaceFlag : ClassFlag, 8, [], pair.Value.Base, [.. pair.Value.Assignable])).ToArray();

        var (bases, extra) = Read(entries, generic: false, declaring: false).DecodeRegistry();

        foreach (var actual in full.Keys)
        {
            foreach (var target in full.Keys)
            {
                Assert.Equal(Walk(actual, target, id => full[id].Base, id => full[id].Assignable),
                    Walk(actual, target, id => bases[id], id => extra[id]));
            }
        }
        Assert.Empty(extra[7]);
        Assert.Equal([6], extra[5]);
    }

    [Fact]
    public void RanksAndSamplesLocateListsPastTheirFirstBlockAndSample()
    {
        var entries = Enumerable.Range(1, 700).Select(id => Entry(id, ClassFlag, 8, [], 0, []) with
        {
            GenericArgumentTypeIds = id % 3 == 0 ? [.. Enumerable.Range(1, id % 5 + 1)] : [],
            RelatedTypeId = id % 7 == 0 ? id - 1 : 0,
        }).ToArray();

        var reader = Read(entries, generic: true, declaring: true);

        foreach (var entry in entries)
        {
            Assert.Equal(entry.GenericArgumentTypeIds.IsEmpty ? null : [.. entry.GenericArgumentTypeIds],
                reader.GenericArguments(entry.TypeId));
            Assert.Equal(entry.RelatedTypeId, reader.RelatedType(entry.TypeId));
        }
    }

    [Fact]
    public void SectionsOnlyCoreLibReadsAreLeftOutUnlessAsked()
    {
        var entry = Entry(1, ClassFlag, 8, [], 0, []) with { GenericArgumentTypeIds = [1], RelatedTypeId = 1 };

        var reader = Read([entry], generic: false, declaring: false);

        Assert.Equal(0u, reader.Header(17));
        Assert.Equal(0u, reader.Header(19));
        Assert.True(Encode([entry], generic: true, declaring: true).Length >
            Encode([entry], generic: false, declaring: false).Length);
    }

    // The program assembly table follows the padded bit stream at a multiple of eight bytes, at header field 20's
    // offset; without one the field is zero. Its indexes widen the assembly section even where no type has them.
    [Fact]
    public void TheProgramAssemblyTableFollowsTheBitStreamAtAnAlignedOffset()
    {
        var entry = Entry(1, ClassFlag, 8, [], 0, []) with { AssemblyIndex = 1 };
        var encoder = new RuntimeTypeTableEncoder();
        var request = new RuntimeTypeTableRequest([entry], 8, false, false, false) { IncludeAssemblies = true };
        ImmutableArray<byte> assemblyTable = [1, 2, 3, 4, 5, 6, 7, 8, 9];

        var without = encoder.Encode(request);
        var with = encoder.Encode(request with { AssemblyTable = assemblyTable, HighestAssemblyIndex = 6 });

        Assert.Equal(0u, new RuntimeTypeTableReader([.. without]).Header(20));
        var reader = new RuntimeTypeTableReader([.. with]);
        var offset = (int)reader.Header(20);
        Assert.Equal(0, offset % 8);
        Assert.True(offset >= without.Length - RuntimeTypeTableEncoder.Padding);
        Assert.Equal(assemblyTable, with[offset..]);
        Assert.Equal(3, reader.AssemblyBits);
        Assert.Equal(1, reader.Assembly(1));
    }

    // The native runtime registers types from the flag words just past the header the encoder writes.
    [Fact]
    public void TheRuntimeAndTestHostsReadFlagWordsPastTheEncodersHeader()
    {
        var root = NetWasm.TestInfrastructure.TestAssets.FindRepositoryRoot();
        var runtime = File.ReadAllText(Path.Combine(root, "src/NetWasm.Runtime/native_runtime.c"));
        var testHost = File.ReadAllText(Path.Combine(root, "tests/NetWasm.Compiler.Tests/Correctness/runtime-type-table.cjs"));

        Assert.Contains($"#define TYPE_TABLE_HEADER_BITS ({RuntimeTypeTableEncoder.HeaderFields}u * 32u)", runtime,
            StringComparison.Ordinal);
        Assert.Contains($"const HEADER_BITS = {RuntimeTypeTableEncoder.HeaderFields} * 32;", testHost, StringComparison.Ordinal);
    }

    [Fact]
    public void IdenticalReferenceBitmapsShareOnePoolEntry()
    {
        RuntimeTypeTableEntry[] entries =
        [
            Entry(1, ClassFlag, 16, [8], 0, []),
            Entry(2, ClassFlag, 24, [8], 0, []),
            Entry(3, ClassFlag, 24, [16], 0, []),
            Entry(4, ClassFlag, 32, [], 0, []),
        ];

        var reader = Read(entries, generic: false, declaring: false);

        Assert.Equal(2u, reader.Header(12));
        Assert.Equal(reader.Layout(1).Bitmap, reader.Layout(2).Bitmap);
        Assert.Empty(reader.Layout(4).Bitmap);
    }

    [Fact]
    public void AnEmptyTableHasOnlyItsHeaderAndPadding()
    {
        var reader = Read([], generic: false, declaring: false);

        Assert.Equal(1, reader.Capacity);
        Assert.Equal(0u, reader.FlagWord(0));
    }

    [Fact]
    public void RejectsWhatTheFormatCannotHold()
    {
        var encoder = new RuntimeTypeTableEncoder();
        var valid = Entry(1, ClassFlag, 8, [], 0, []);

        Assert.Throws<ArgumentNullException>(() => encoder.Encode(null!));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new(default, 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid], 2, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid], 8, false, false, false) { Capacity = 1 }));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid, valid], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { TypeId = 0 }], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { Flags = RuntimeTypeTableEncoder.FinalizerFlag }], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { BaseTypeId = 2 }], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { RelatedTypeId = 9 }], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { AssignableTypeIds = [3] }], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { ReferenceOffsets = [4] }], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { ReferenceOffsets = [8] }], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { GenericDefinitionTypeId = 2 }], 8, false, false, false)));
    }

    // A type's record is an index into the distinct shapes: its flag word, layout and, when the
    // program reads definitions, generic definition. Types alike share one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TypesAlikeShareOneShapeWithTheirDefinition(bool definitions)
    {
        RuntimeTypeTableEntry[] entries =
        [
            Entry(1, ClassFlag, 8, [], 0, []),
            Entry(2, ClassFlag, 8, [], 1, []) with { GenericArgumentTypeIds = [3] },
            Entry(3, ClassFlag, 0, [], 0, []),
            Entry(4, ClassFlag, 8, [], 1, []) with { GenericArgumentTypeIds = [1], GenericDefinitionTypeId = 2 },
            Entry(5, ClassFlag, 8, [], 1, []) with { GenericArgumentTypeIds = [4], GenericDefinitionTypeId = 2 },
            Entry(6, ClassFlag, 8, [], 1, []) with { GenericArgumentTypeIds = [4, 1], GenericDefinitionTypeId = 7 },
            Entry(7, ClassFlag, 8, [], 1, []),
        ];

        var reader = new RuntimeTypeTableReader([.. new RuntimeTypeTableEncoder().Encode(new([.. entries], 8, true, false, definitions))]);

        Assert.Equal(definitions ? [0, 0, 0, 2, 2, 7, 0] : [0, 0, 0, 0, 0, 0, 0],
            entries.Select(entry => reader.GenericDefinition(entry.TypeId)));
        Assert.Equal(definitions ? 5 : 3, reader.Shapes);
        Assert.All(entries, entry => Assert.Equal(ClassFlag | RuntimeTypeTableEncoder.RegisteredFlag, reader.FlagWord(entry.TypeId)));
        Assert.Equal([4, 1], reader.GenericArguments(6)!);
        Assert.Equal(0, reader.Layout(3).Size);
        Assert.Equal(8, reader.Layout(5).Size);
    }

    // With assemblies, a section holds the entry assembly's index and one run per stretch of registered type IDs
    // in one assembly, an unused ID between them not breaking a run; the shapes stay as they are without it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AssemblyRunsCoverConsecutiveTypesOfOneAssembly(bool assemblies)
    {
        RuntimeTypeTableEntry[] entries =
        [
            Entry(1, ClassFlag, 8, [], 0, []) with { AssemblyIndex = 1 },
            Entry(2, ClassFlag, 8, [], 1, []) with { AssemblyIndex = 1, GenericDefinitionTypeId = 4 },
            Entry(4, ClassFlag, 8, [], 1, []) with { AssemblyIndex = 1 },
            Entry(5, ClassFlag, 8, [], 1, []) with { AssemblyIndex = 2 },
            Entry(6, ClassFlag, 8, [], 1, []) with { AssemblyIndex = 3 },
            Entry(7, ClassFlag, 8, [], 1, []) with { AssemblyIndex = 3 },
            Entry(8, ClassFlag, 8, [], 1, []) with { AssemblyIndex = 1 },
        ];

        var reader = new RuntimeTypeTableReader([.. new RuntimeTypeTableEncoder().Encode(
            new([.. entries], 8, false, false, true) { IncludeAssemblies = assemblies, EntryAssemblyIndex = assemblies ? 2 : 0 })]);

        Assert.Equal(assemblies ? [1, 1, 1, 2, 3, 3, 1] : [0, 0, 0, 0, 0, 0, 0],
            entries.Select(entry => reader.Assembly(entry.TypeId)));
        Assert.Equal(assemblies ? 4 : 0, reader.AssemblyRuns);
        Assert.Equal(assemblies ? 2 : 0, reader.AssemblyBits);
        Assert.Equal([0, 4, 0, 0, 0, 0, 0], entries.Select(entry => reader.GenericDefinition(entry.TypeId)));
        Assert.Equal(assemblies ? 2 : 0, reader.EntryAssembly);
        Assert.Equal(3, reader.Shapes);
        Assert.All(entries, entry => Assert.Equal(8, reader.Layout(entry.TypeId).Size));
    }

    // With TypeAttributes, the distinct values follow the flag words, without the bits the flag words
    // hold, and each shape indexes its type's; types that differ only in their attributes take their
    // own shapes. The bases still read past them.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShapesIndexTypeAttributesWhenAsked(bool attributes)
    {
        RuntimeTypeTableEntry[] entries =
        [
            Entry(1, ClassFlag, 8, [], 0, []) with { TypeAttributes = 0x100001 },
            Entry(2, ClassFlag, 8, [], 1, []) with { TypeAttributes = 0x100001 },
            Entry(3, ClassFlag | SealedFlag, 8, [], 1, []) with { TypeAttributes = 0x2101 },
            Entry(4, ClassFlag, 8, [], 1, []) with { TypeAttributes = 0x1 },
        ];

        var reader = new RuntimeTypeTableReader([.. new RuntimeTypeTableEncoder().Encode(
            new([.. entries], 8, false, false, false) { IncludeTypeAttributes = attributes })]);

        Assert.Equal(attributes ? 2 : 0, reader.AttributeBits);
        Assert.Equal(attributes ? 4 : 3, reader.Shapes);
        if (attributes)
        {
            Assert.Equal([0x100001, 0x100001, 0x2101, 0x1], entries.Select(entry => reader.Attributes(entry.TypeId)));
        }
        Assert.Equal([0, 1, 1, 1], reader.DecodeRegistry().Bases[1..]);
    }

    // With interfaces, a bit per listed assignable ID says the type implements it, and a type keeps an
    // interface it implements that its base reaches only through variance; without, the base hides it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AssignableListsMarkTheInterfacesATypeImplements(bool interfaces)
    {
        RuntimeTypeTableEntry[] entries =
        [
            Entry(1, ClassFlag, 8, [], 0, [5]),
            Entry(2, ClassFlag, 8, [], 1, [5, 6]) with { ImplementedInterfaceTypeIds = [5, 6] },
            Entry(3, ClassFlag, 8, [], 0, [6]),
            Entry(5, InterfaceFlag, 0, [], 0, []),
            Entry(6, InterfaceFlag, 0, [], 0, []),
        ];

        var reader = new RuntimeTypeTableReader([.. new RuntimeTypeTableEncoder().Encode(
            new([.. entries], 8, false, false, false) { IncludeInterfaces = interfaces })]);

        Assert.Equal(interfaces ? [5, 6] : [6], reader.DecodeRegistry().Assignable[2]);
        if (interfaces)
        {
            Assert.Equal([5, 6], reader.Interfaces(2));
            Assert.Empty(reader.Interfaces(1));
            Assert.Empty(reader.Interfaces(3));
            Assert.Empty(reader.Interfaces(4));
        }
    }

    [Fact]
    public void RejectsAssemblyIndexesTheTableCannotHold()
    {
        var encoder = new RuntimeTypeTableEncoder();
        var valid = Entry(1, ClassFlag, 8, [], 0, []) with { AssemblyIndex = 1 };

        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { AssemblyIndex = 0 }], 8, false, false, false)
        {
            IncludeAssemblies = true,
        }));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid with { AssemblyIndex = -1 }], 8, false, false, false)));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid], 8, false, false, false) { EntryAssemblyIndex = 1 }));
        Assert.Throws<ArgumentException>(() => encoder.Encode(new([valid], 8, false, false, false)
        {
            IncludeAssemblies = true,
            EntryAssemblyIndex = -1,
        }));
    }

    // A section's IDs are indexes into its distinct IDs where that is smaller, and type IDs where not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RepeatedIdsGoThroughADictionary(bool repeated)
    {
        var entries = Enumerable.Range(1, 64).Select(id => Entry(id, ClassFlag, 8, [], 0, []) with
        {
            GenericArgumentTypeIds = id > 2 ? [repeated ? id % 2 + 1 : id - 1, repeated ? 1 : id - 2] : [],
            RelatedTypeId = id > 1 ? (repeated ? 1 : id - 1) : 0,
        }).ToArray();

        var reader = Read(entries, generic: true, declaring: true);

        Assert.Equal(repeated ? 2 : 0, reader.DictionarySize(17));
        Assert.Equal(repeated ? 1 : 0, reader.DictionarySize(19));
        foreach (var entry in entries)
        {
            Assert.Equal(entry.GenericArgumentTypeIds.IsEmpty ? null : [.. entry.GenericArgumentTypeIds],
                reader.GenericArguments(entry.TypeId));
            Assert.Equal(entry.RelatedTypeId, reader.RelatedType(entry.TypeId));
        }
    }

    [Fact]
    public void BitWriterPatchesFieldsAndRejectsValuesTooWide()
    {
        var writer = new RuntimeTypeTableBitWriter();
        writer.Write(0b101, 3);
        writer.Write(0, 32);
        writer.Patch(3, 0xF00Du, 16);
        writer.Patch(0, 0b010, 3);

        var reader = new RuntimeTypeTableReader([.. writer.ToBytes(8)]);

        Assert.Equal(0b010u, reader.Read(0, 3));
        Assert.Equal(0xF00Du, reader.Read(3, 16));
        Assert.Equal(0, RuntimeTypeTableBitWriter.Width(0));
        Assert.Equal(1, RuntimeTypeTableBitWriter.Width(1));
        Assert.Equal(10, RuntimeTypeTableBitWriter.Width(816));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.Write(8, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.Write(0, 33));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.Patch(30, 0, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.Patch(-1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.ToBytes(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuntimeTypeTableBitWriter.Width(-1));
    }

    [Fact]
    public void BitWriterPadsToAMultipleOfBytes()
    {
        var writer = new RuntimeTypeTableBitWriter();
        writer.PadTo(16);
        Assert.Equal(0, writer.Length);
        writer.Write(0x1FF, 9);
        writer.PadTo(16);
        Assert.Equal(128, writer.Length);
        writer.PadTo(16);
        Assert.Equal(128, writer.Length);
        writer.Write(1, 1);

        byte[] expected = [0xFF, 1, .. new byte[14], 1];
        Assert.Equal(expected, writer.ToBytes(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.PadTo(0));
    }

    // Every reader takes a section's start from the header, so it reads the same wherever the section starts.
    [Theory]
    [InlineData(8)]
    [InlineData(64)]
    public void SectionsWithPlacesOfTheirOwnReadBackTheSame(int multiple)
    {
        var request = EditedTable([.. Enumerable.Range(1, 9).Select(Edited)]);

        var together = new RuntimeTypeTableReader([.. new RuntimeTypeTableEncoder().Encode(request)]);
        var table = new RuntimeTypeTableEncoder().Encode(request with { SectionMultiple = multiple });

        var apart = new RuntimeTypeTableReader([.. table]);
        Assert.All(Sections, field => Assert.Equal(0u, apart.Header(field) % (uint)(multiple * 8)));
        Assert.Contains(Sections, field => together.Header(field) % (uint)(multiple * 8) != 0);
        Assert.Equal(0u, apart.Header(AssemblyTable) % (uint)multiple);
        Assert.Equal(request.AssemblyTable, table[(int)apart.Header(AssemblyTable)..]);
        AssertSame(request, together, apart);
    }

    // An edit's type is written where its sections have room, and all behind them stays where it is.
    [Fact]
    public void AnAddedTypeMovesNoSectionWithRoom()
    {
        var entries = Enumerable.Range(1, 9).Select(Edited).ToArray();
        var request = EditedTable([.. entries]) with { SectionMultiple = 64 };
        RuntimeTypeTableEncoder encoder = new();

        var running = encoder.Encode(request);
        var edited = encoder.Encode(request with { Entries = [.. entries, Edited(10)] });

        Assert.Equal(running.Length, edited.Length);
        var (before, after) = (new RuntimeTypeTableReader([.. running]), new RuntimeTypeTableReader([.. edited]));
        Assert.All(Sections.Append(AssemblyTable), field => Assert.Equal(before.Header(field), after.Header(field)));
        AssertSame(request, before, after);
        Assert.Equal([10, 3], after.GenericArguments(10)!);
    }

    // The explicit bases of 128 types that have none take 128 bits, which fill the section's 16 bytes: the next section starts right
    // behind them. The first type with one goes past them and moves what follows by one place; the next has room there.
    [Fact]
    public void AnAddedTypeThatFillsASectionMovesTheOnesBehindIt()
    {
        var entries = Enumerable.Range(1, 9).Select(id => Entry(id, ClassFlag, 8, [], 0, [id])).ToArray();
        var request = new RuntimeTypeTableRequest([.. entries], 8, false, false, false) { Capacity = 128, SectionMultiple = 16, AssemblyTable = [1, 2, 3] };
        RuntimeTypeTableEntry[] added = [Entry(10, ClassFlag, 8, [], 4, [10]), Entry(11, ClassFlag, 8, [], 5, [11])];
        RuntimeTypeTableEncoder encoder = new();

        var full = new RuntimeTypeTableReader([.. encoder.Encode(request)]);
        var crossed = encoder.Encode(request with { Entries = [.. entries, added[0]] });
        var moved = new RuntimeTypeTableReader([.. crossed]);
        var filled = new RuntimeTypeTableReader([.. encoder.Encode(request with { Entries = [.. entries, .. added] })]);

        Assert.Equal(128u, full.Header(ExplicitBases + 1) - full.Header(ExplicitBases));
        Assert.Equal(full.Header(ExplicitBases), moved.Header(ExplicitBases));
        Assert.Equal(full.Header(ExplicitBases + 1) + 128, moved.Header(ExplicitBases + 1));
        Assert.Equal(full.Header(AssemblyTable) + 16, moved.Header(AssemblyTable));
        Assert.Equal(request.AssemblyTable, crossed[(int)moved.Header(AssemblyTable)..]);
        Assert.Equal(moved.Header(ExplicitBases + 1), filled.Header(ExplicitBases + 1));
        Assert.Equal((0, 4), (moved.DecodeRegistry().Bases[9], moved.DecodeRegistry().Bases[10]));
        Assert.Equal((4, 5), (filled.DecodeRegistry().Bases[10], filled.DecodeRegistry().Bases[11]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-8)]
    [InlineData(12)]
    public void RejectsPlacesThatDoNotAlignTheAssemblyTable(int multiple) =>
        Assert.Throws<ArgumentException>(() => new RuntimeTypeTableEncoder().Encode(EditedTable([Edited(1)]) with { SectionMultiple = multiple }));

    private const int ExplicitBases = 15;
    private const int AssemblyTable = 20;
    private static readonly int[] Sections = [5, 6, 7, 8, 10, 13, 15, 16, 17, 19];

    private static RuntimeTypeTableRequest EditedTable(ImmutableArray<RuntimeTypeTableEntry> entries) => new(entries, 8, true, true, true)
    {
        Capacity = 64,
        IncludeAssemblies = true,
        IncludeInterfaces = true,
        IncludeTypeAttributes = true,
        AssemblyTable = [1, 2, 3, 4, 5],
    };

    // A type with something in every section.
    private static RuntimeTypeTableEntry Edited(int id) => Entry(id, ClassFlag, 8 + id % 3 * 8, id % 3 == 0 ? [] : [8], id > 5 ? 2 : 0, [.. new[] { id, 1, 3 }.Distinct()]) with
    {
        GenericArgumentTypeIds = [id, 3],
        RelatedTypeId = 1,
        GenericDefinitionTypeId = 1,
        AssemblyIndex = 1 + id / 4,
        TypeAttributes = id % 2,
        ImplementedInterfaceTypeIds = [3],
    };

    private static void AssertSame(RuntimeTypeTableRequest request, RuntimeTypeTableReader expected, RuntimeTypeTableReader actual)
    {
        var (registry, same) = (expected.DecodeRegistry(), actual.DecodeRegistry());
        foreach (var id in request.Entries.Select(static entry => entry.TypeId))
        {
            Assert.Equal(expected.FlagWord(id), actual.FlagWord(id));
            Assert.Equal(expected.GenericDefinition(id), actual.GenericDefinition(id));
            Assert.Equal(expected.Attributes(id), actual.Attributes(id));
            Assert.Equal(expected.Assembly(id), actual.Assembly(id));
            Assert.Equal(expected.Interfaces(id), actual.Interfaces(id));
            Assert.Equal(expected.GenericArguments(id), actual.GenericArguments(id));
            Assert.Equal(expected.RelatedType(id), actual.RelatedType(id));
            var (layout, other) = (expected.Layout(id), actual.Layout(id));
            AssertLayout(other, layout.Size, layout.Bitmap, layout.ValueSize, layout.Payload, layout.ValueBitmap);
            Assert.Equal(registry.Bases[id], same.Bases[id]);
            Assert.Equal(registry.Assignable[id], same.Assignable[id]);
        }
    }

    private static int Walk(int actual, int target, Func<int, int> baseOf, Func<int, int[]> listOf)
    {
        for (; actual != 0; actual = baseOf(actual))
        {
            if (actual == target || listOf(actual).Contains(target))
            {
                return 1;
            }
        }
        return 0;
    }

    private static void AssertLayout(
        (int Size, bool[] Bitmap, int ValueSize, int Payload, bool[] ValueBitmap) layout,
        int size, bool[] bitmap, int valueSize, int payload, bool[] valueBitmap)
    {
        Assert.Equal(size, layout.Size);
        Assert.Equal(bitmap, layout.Bitmap);
        Assert.Equal(valueSize, layout.ValueSize);
        Assert.Equal(payload, layout.Payload);
        Assert.Equal(valueBitmap, layout.ValueBitmap);
    }

    private static RuntimeTypeTableEntry Entry(int id, uint flags, int size, int[] references, int baseType, int[] assignable) =>
        new(id, flags, size, [.. references], baseType, [.. assignable]);

    private static RuntimeTypeTableReader Read(RuntimeTypeTableEntry[] entries, bool generic, bool declaring) =>
        new([.. Encode(entries, generic, declaring)]);

    private static ImmutableArray<byte> Encode(RuntimeTypeTableEntry[] entries, bool generic, bool declaring) =>
        new RuntimeTypeTableEncoder().Encode(new([.. entries], 8, generic, declaring, false));
}
