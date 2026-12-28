// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class RuntimeTypeTableDecoderTests
{
    private const uint Class = 1, ValueType = 2;

    // Every section a program may leave out, in a table whose sections follow one another and in one an edit may add to.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(63)]
    public void WhatIsReadEncodesToTheSameBytes(int sections)
    {
        foreach (var multiple in new int?[] { null, 16, 4096 })
        {
            foreach (var referenceSize in new[] { 4, 8 })
            {
                var request = Request(sections, referenceSize, multiple);
                var table = new RuntimeTypeTableEncoder().Encode(request);

                Assert.Equal(table, new RuntimeTypeTableEncoder().Encode(Decode(table, request)));
            }
        }
    }

    [Fact]
    public void ATypeComesBackAsItWas()
    {
        var request = Request(63, 8, null);

        var read = Decode(new RuntimeTypeTableEncoder().Encode(request), request);

        var (value, expected) = (read.Entries.Single(static entry => entry.TypeId == 6), request.Entries.Single(static entry => entry.TypeId == 6));
        Assert.Equal((expected.Flags, expected.ObjectSize, expected.BaseTypeId, expected.HasFinalizer), (value.Flags, value.ObjectSize, value.BaseTypeId, value.HasFinalizer));
        Assert.Equal(expected.ReferenceOffsets, value.ReferenceOffsets);
        Assert.Equal((expected.Value!.Size, expected.Value.BoxedPayloadOffset), (value.Value!.Size, value.Value.BoxedPayloadOffset));
        Assert.Equal(expected.Value.ReferenceOffsets, value.Value.ReferenceOffsets);
        Assert.Equal(expected.GenericArgumentTypeIds, value.GenericArgumentTypeIds);
        Assert.Equal((expected.RelatedTypeId, expected.GenericDefinitionTypeId, expected.AssemblyIndex, expected.TypeAttributes),
            (value.RelatedTypeId, value.GenericDefinitionTypeId, value.AssemblyIndex, value.TypeAttributes));
        Assert.Equal(expected.ImplementedInterfaceTypeIds, value.ImplementedInterfaceTypeIds);
        Assert.Equal(request.EntryAssemblyIndex, read.EntryAssemblyIndex);
        Assert.Equal(request.AssemblyTable, read.AssemblyTable);
        Assert.Equal(request.Capacity, read.Capacity);
        Assert.Null(read.Entries.Single(static entry => entry.TypeId == 5).Value);
    }

    [Fact]
    public void AnotherFormatIsNotRead()
    {
        var request = Request(0, 8, null);
        var table = new RuntimeTypeTableEncoder().Encode(request).SetItem(0, 9);

        Assert.Throws<ArgumentException>("table", () => Decode(table, request));
        Assert.Throws<ArgumentNullException>("form", () => new RuntimeTypeTableDecoder().Decode(table.AsSpan(), null!));
    }

    // Types of a class, an interface and a boxed value, some with a finalizer, a base type of their own, an unused number between
    // them, more of one kind than a rank block or a sample covers, and numbers an edit may still use.
    private static RuntimeTypeTableRequest Request(int sections, int referenceSize, int? multiple)
    {
        bool Has(int section) => (sections & section) != 0;
        var entries = Enumerable.Range(1, 300).Where(static id => id != 4).Select(id => new RuntimeTypeTableEntry(id, id % 3 == 0 ? ValueType : Class,
            16 + id % 5 * 8, id % 4 == 1 ? [] : id % 5 < 2 ? [8] : [8, id % 5 * 8], id > 7 ? id % 7 == 0 ? 2 : 1 : 0,
            [.. new[] { id, 1, 3, id % 11 + 5 }.Distinct()])
        {
            HasFinalizer = id % 10 == 0,
            Value = id % 3 == 0 ? new(8 + id % 5 * 8, 8, id % 2 == 0 ? [0] : []) : null,
            GenericArgumentTypeIds = id % 2 == 0 ? [1, id % 9 + 5] : [],
            RelatedTypeId = id % 5 == 1 ? 3 : 0,
            GenericDefinitionTypeId = id % 6 == 0 ? 2 : 0,
            AssemblyIndex = Has(8) ? 1 + id / 40 : 0,
            TypeAttributes = Has(16) ? 1 + id % 2 : 0,
            ImplementedInterfaceTypeIds = id % 3 == 0 ? [3] : [],
        }).ToImmutableArray();
        return new(entries, referenceSize, Has(1), Has(2), Has(4))
        {
            Capacity = 340,
            SectionMultiple = multiple,
            IncludeAssemblies = Has(8),
            EntryAssemblyIndex = Has(8) ? 2 : 0,
            HighestAssemblyIndex = Has(8) ? 9 : 0,
            AssemblyTable = Has(8) ? [1, 2, 3, 4, 5] : [],
            IncludeTypeAttributes = Has(16),
            IncludeInterfaces = Has(32),
        };
    }

    private static RuntimeTypeTableRequest Decode(ImmutableArray<byte> table, RuntimeTypeTableRequest request) =>
        new RuntimeTypeTableDecoder().Decode(table.AsSpan(), new(request.ReferenceSize, request.SectionMultiple, request.IncludeTypeAttributes, request.IncludeInterfaces));
}
