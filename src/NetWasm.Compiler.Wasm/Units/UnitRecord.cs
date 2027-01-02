// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A unit record read in place; strings and the body are views of the segment.</summary>
internal readonly ref struct UnitRecord
{
    private readonly UnitSegment _segment;
    private readonly ReadOnlySpan<byte> _bytes;

    public UnitRecord(UnitSegment segment, int offset)
    {
        _segment = segment;
        var start = segment.RecordsOffset + offset;
        var head = segment.Bytes(start, UnitStoreFormat.FixedRecordSize);
        _bytes = segment.Bytes(start, UnitRecordSize.Of(head));
    }

    public ReadOnlySpan<char> Identity => _segment.String(Ref(0));
    public UnitFingerprint Input => new(
        BinaryPrimitives.ReadUInt64LittleEndian(_bytes[8..]),
        BinaryPrimitives.ReadUInt64LittleEndian(_bytes[16..]));
    public int InstructionCount => BinaryPrimitives.ReadInt32LittleEndian(_bytes[24..]);
    public NetWasm.Compiler.Core.CliValueKind Result => (NetWasm.Compiler.Core.CliValueKind)_bytes[28];
    public bool IsAggressiveInlining => (_bytes[29] & 1) != 0;
    public bool IsNoInlining => (_bytes[29] & 2) != 0;
    public bool HasRootMap => (_bytes[29] & 4) != 0;
    public ReadOnlySpan<byte> RootMapBytes => HasRootMap ? _segment.Blob(Ref(72)) : default;
    public int RootMapQueryCount => BinaryPrimitives.ReadInt32LittleEndian(_bytes[80..]);
    public int CallSiteCount => BinaryPrimitives.ReadInt32LittleEndian(_bytes[88..]);

    // The call of the program as read each of the body's calls makes (WasmFunctionDefinition.CallSites).
    public ImmutableArray<long> CallSites()
    {
        var sites = ImmutableArray.CreateBuilder<long>(CallSiteCount);
        for (var index = 0; index < CallSiteCount; index++)
            sites.Add(BinaryPrimitives.ReadInt64LittleEndian(_bytes[(CallSitesStart + index * UnitStoreFormat.CallSiteSize)..]));
        return sites.MoveToImmutable();
    }
    public int RootMapQueryId(int index) => BinaryPrimitives.ReadInt32LittleEndian(
        _bytes[(RootMapQueriesStart + Checked(index, RootMapQueryCount) * 4)..]);

    public ImmutableArray<UnitDependency> Dependencies()
    {
        var dependencies = ImmutableArray.CreateBuilder<UnitDependency>(QueryCount);
        for (var index = 0; index < QueryCount; index++) dependencies.Add(_segment.Query(QueryId(index)).ToDependency());
        return dependencies.MoveToImmutable();
    }

    public ImmutableArray<UnitDependency> RootMapDependencies()
    {
        var dependencies = ImmutableArray.CreateBuilder<UnitDependency>(RootMapQueryCount);
        for (var index = 0; index < RootMapQueryCount; index++)
        {
            var query = _segment.Query(RootMapQueryId(index));
            dependencies.Add(query.ToDependency());
        }
        return dependencies.MoveToImmutable();
    }
    public int ParameterCount => BinaryPrimitives.ReadUInt16LittleEndian(_bytes[30..]);
    // The results after the first, stored after the parameters.
    public int MoreResultCount => _bytes[84];
    // The program's numbers in the body, as the unit was compiled.
    public UnitCodeNumbers Numbers => UnitCodeNumbersCodec.Read(Ref(96) is not 0 and var numbers ? _segment.Blob(numbers) : default, _segment.Order);
    public ReadOnlySpan<char> FunctionName => _segment.String(Ref(32));
    public ReadOnlySpan<char> EnvironmentKey => _segment.String(Ref(40));
    public ReadOnlySpan<byte> Body => _segment.Blob(Ref(48));
    public int RelocationCount => BinaryPrimitives.ReadInt32LittleEndian(_bytes[56..]);
    public int QueryCount => BinaryPrimitives.ReadInt32LittleEndian(_bytes[60..]);
    public int BlockCount => BinaryPrimitives.ReadInt32LittleEndian(_bytes[64..]);
    public int GroupWords => BinaryPrimitives.ReadInt32LittleEndian(_bytes[68..]);
    // Whether the unit records its method's exception groups, so planning can use them
    // without structuring the method.
    public bool HasExceptionGroups => GroupWords >= 0;

    public ImmutableArray<UnitExceptionGroup> ExceptionGroups() => GroupWords <= 0
        ? []
        : UnitExceptionGroupReader.Read(
            _bytes.Slice(BlocksStart + BlockCount * UnitStoreFormat.BlockSize, GroupWords * 4));

    public NetWasm.Compiler.Core.CliValueKind Parameter(int index) =>
        (NetWasm.Compiler.Core.CliValueKind)_bytes[UnitStoreFormat.FixedRecordSize + Checked(index, ParameterCount)];

    public NetWasm.Compiler.Core.CliValueKind MoreResult(int index) =>
        (NetWasm.Compiler.Core.CliValueKind)_bytes[UnitStoreFormat.FixedRecordSize + ParameterCount +
            Checked(index, MoreResultCount)];

    public UnitRelocationRecord Relocation(int index)
    {
        var at = RelocationsStart + Checked(index, RelocationCount) * UnitStoreFormat.RelocationSize;
        return new(BinaryPrimitives.ReadInt32LittleEndian(_bytes[at..]), _bytes[at + 4],
            (WasmIndexSpace)_bytes[at + 5], _bytes[at + 6] != 0);
    }

    public ReadOnlySpan<char> RelocationSymbol(int index) => _segment.String(BinaryPrimitives.ReadInt64LittleEndian(
        _bytes[(RelocationsStart + Checked(index, RelocationCount) * UnitStoreFormat.RelocationSize + 8)..]));

    public int QueryId(int index) => BinaryPrimitives.ReadInt32LittleEndian(
        _bytes[(QueriesStart + Checked(index, QueryCount) * 4)..]);

    public (int Block, int Count) Block(int index)
    {
        var at = BlocksStart + Checked(index, BlockCount) * UnitStoreFormat.BlockSize;
        return (BinaryPrimitives.ReadInt32LittleEndian(_bytes[at..]),
            BinaryPrimitives.ReadInt32LittleEndian(_bytes[(at + 4)..]));
    }

    private int RelocationsStart => UnitStoreFormat.FixedRecordSize + UnitStoreFormat.Align8(ParameterCount + MoreResultCount);
    private int QueriesStart => RelocationsStart + RelocationCount * UnitStoreFormat.RelocationSize;
    private int BlocksStart => QueriesStart + UnitStoreFormat.Align8(QueryCount * 4);
    private int RootMapQueriesStart => BlocksStart + BlockCount * UnitStoreFormat.BlockSize +
        UnitStoreFormat.Align8(Math.Max(0, GroupWords) * 4);
    private int CallSitesStart => RootMapQueriesStart + UnitStoreFormat.Align8(RootMapQueryCount * 4);
    private long Ref(int at) => BinaryPrimitives.ReadInt64LittleEndian(_bytes[at..]);

    private static int Checked(int index, int count) =>
        (uint)index < (uint)count ? index : throw new ArgumentOutOfRangeException(nameof(index));
}
