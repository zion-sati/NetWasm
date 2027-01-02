// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public sealed class WasmFunctionAdditionWriter(IWasmOffsetSectionGuard sections) : IWasmFunctionAdditionWriter
{
    private const byte TypeSection = 1;
    private const byte FunctionSection = 3;
    private const byte TableSection = 4;
    private const byte ElementSection = 9;
    private const byte CodeSection = 10;
    private const byte LimitsMinimumAndMaximum = 1;
    private const uint ActiveInFirstTable = 0;
    private const uint ActiveInNamedTable = 2;
    private const byte FunctionElements = 0;

    private readonly IWasmOffsetSectionGuard _sections = sections ?? throw new ArgumentNullException(nameof(sections));

    public byte[] Write(byte[] coreModule, WasmFunctionAdditions additions)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(additions);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        _sections.Check(coreModule, parsed.CustomSections);
        var output = new WasmMergeSink(coreModule.Length);
        output.Write(coreModule.AsSpan(0, WasmBinaryFormat.Header.Length));
        // A module without a table or an element section gets one where it belongs.
        var hasTables = additions.Slots is null;
        var hasElements = hasTables;
        var at = WasmBinaryFormat.Header.Length;
        while (at < coreModule.Length)
        {
            var start = at;
            var id = WasmMergeRead.Byte(coreModule, ref at);
            var size = WasmMergeRead.Unsigned(coreModule, ref at);
            var entries = at;
            WasmMergeRead.Bytes(coreModule, ref at, size);
            if (!hasTables && WasmSectionOrder.Follows(id, TableSection))
            {
                output.Section(TableSection, WithTable(Single(), additions.Slots!));
                hasTables = true;
            }
            if (!hasElements && WasmSectionOrder.Follows(id, ElementSection))
            {
                output.Section(ElementSection, WithElements(Single(), additions.Slots!));
                hasElements = true;
            }
            switch (id)
            {
                case TypeSection:
                    output.Section(id, WithTypes(Extended(coreModule, entries, at, additions.Types.Count), additions));
                    break;
                case FunctionSection:
                    output.Section(id, WithFunctions(Extended(coreModule, entries, at, additions.Functions.Count), additions));
                    break;
                case TableSection when !hasTables:
                    output.Section(id, additions.Slots!.Table.IsModules
                        ? WithGrownTable(coreModule, parsed, additions.Slots)
                        : WithTable(Extended(coreModule, entries, at, 1), additions.Slots));
                    hasTables = true;
                    break;
                case ElementSection when !hasElements:
                    output.Section(id, WithElements(Extended(coreModule, entries, at, 1), additions.Slots!));
                    hasElements = true;
                    break;
                case CodeSection:
                    output.Section(id, Code(coreModule, parsed, additions));
                    break;
                default:
                    output.Write(coreModule.AsSpan(start, at - start));
                    break;
            }
        }
        return output.ToArray();
    }

    // A section's entries as they are, counted with the ones to follow.
    private static WasmMergeSink Extended(byte[] coreModule, int at, int end, int added)
    {
        var section = new WasmMergeSink(end - at + 16);
        section.Unsigned(WasmMergeRead.Unsigned(coreModule, ref at) + (uint)added);
        section.Write(coreModule.AsSpan(at, end - at));
        return section;
    }

    // A section the module does not have, for one entry.
    private static WasmMergeSink Single()
    {
        var section = new WasmMergeSink();
        section.Unsigned(1);
        return section;
    }

    private static WasmMergeSink WithTypes(WasmMergeSink section, WasmFunctionAdditions additions)
    {
        foreach (var type in additions.Types) section.Write(type);
        return section;
    }

    private static WasmMergeSink WithFunctions(WasmMergeSink section, WasmFunctionAdditions additions)
    {
        foreach (var function in additions.Functions) section.Unsigned(function.Type);
        return section;
    }

    // The new table holds its functions and nothing else: it is not exported and cannot grow.
    private static WasmMergeSink WithTable(WasmMergeSink section, WasmAddedSlots slots)
    {
        section.Byte(WasmSharedFunctionCode.FuncReference);
        section.Byte(LimitsMinimumAndMaximum);
        section.Unsigned((uint)slots.Functions.Count);
        section.Unsigned((uint)slots.Functions.Count);
        return section;
    }

    // The module's first table with room for as many functions more, at the start and at the most.
    private static WasmMergeSink WithGrownTable(byte[] coreModule, WasmMergeModule parsed, WasmAddedSlots slots)
    {
        var section = new WasmMergeSink();
        section.Unsigned((uint)parsed.Tables.Count);
        var table = parsed.Tables[0];
        var at = table.Start;
        section.Byte(WasmMergeRead.Byte(coreModule, ref at));
        section.Byte(WasmMergeRead.Byte(coreModule, ref at));
        while (at < table.Start + table.Length)
            section.Unsigned((uint)Math.Min(WasmMergeRead.Unsigned(coreModule, ref at) + (ulong)slots.Functions.Count, uint.MaxValue));
        foreach (var other in parsed.Tables.Skip(1)) section.Write(coreModule.AsSpan(other.Start, other.Length));
        return section;
    }

    private static WasmMergeSink WithElements(WasmMergeSink section, WasmAddedSlots slots)
    {
        var table = slots.Table.Index;
        // The short form names no table and fills the first; WebAssembly 1.0 knows only that one.
        section.Unsigned(table == 0 ? ActiveInFirstTable : ActiveInNamedTable);
        if (table > 0) section.Unsigned(table);
        section.Byte(WasmSharedFunctionCode.I32Const);
        section.Signed(slots.Table.FirstSlot);
        section.Byte(WasmSharedFunctionCode.End);
        if (table > 0) section.Byte(FunctionElements);
        section.Unsigned((uint)slots.Functions.Count);
        foreach (var function in slots.Functions) section.Unsigned(function);
        return section;
    }

    private static WasmMergeSink Code(byte[] coreModule, WasmMergeModule parsed, WasmFunctionAdditions additions)
    {
        var section = new WasmMergeSink(coreModule.Length);
        section.Unsigned((uint)(parsed.Bodies.Count + additions.Functions.Count));
        for (var index = 0; index < parsed.Bodies.Count; index++)
        {
            var (start, length) = parsed.Bodies[index];
            Body(section, additions.Bodies[index] is { } replaced ? replaced : coreModule.AsSpan(start, length));
        }
        foreach (var function in additions.Functions) Body(section, function.Body);
        return section;
    }

    private static void Body(WasmMergeSink section, ReadOnlySpan<byte> body)
    {
        section.Unsigned((uint)body.Length);
        section.Write(body);
    }
}
