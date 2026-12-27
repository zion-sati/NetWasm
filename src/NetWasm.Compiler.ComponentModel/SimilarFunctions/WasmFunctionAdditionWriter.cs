// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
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
    private const byte TableKind = 1;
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
        var hasTables = additions.Table.Count == 0;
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
                output.Section(TableSection, WithTable(Single(), additions));
                hasTables = true;
            }
            if (!hasElements && WasmSectionOrder.Follows(id, ElementSection))
            {
                output.Section(ElementSection, WithElements(Single(), parsed, additions));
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
                    output.Section(id, WithTable(Extended(coreModule, entries, at, 1), additions));
                    hasTables = true;
                    break;
                case ElementSection when !hasElements:
                    output.Section(id, WithElements(Extended(coreModule, entries, at, 1), parsed, additions));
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
    private static WasmMergeSink WithTable(WasmMergeSink section, WasmFunctionAdditions additions)
    {
        section.Byte(WasmSharedFunctionCode.FuncReference);
        section.Byte(LimitsMinimumAndMaximum);
        section.Unsigned((uint)additions.Table.Count);
        section.Unsigned((uint)additions.Table.Count);
        return section;
    }

    private static WasmMergeSink WithElements(WasmMergeSink section, WasmMergeModule parsed, WasmFunctionAdditions additions)
    {
        var table = (uint)(parsed.ImportsOfKind[TableKind].Count + parsed.Tables.Count);
        // The short form names no table and fills the first; WebAssembly 1.0 knows only that one.
        section.Unsigned(table == 0 ? ActiveInFirstTable : ActiveInNamedTable);
        if (table > 0) section.Unsigned(table);
        section.Write([WasmSharedFunctionCode.I32Const, 0, WasmSharedFunctionCode.End]);
        if (table > 0) section.Byte(FunctionElements);
        section.Unsigned((uint)additions.Table.Count);
        foreach (var function in additions.Table) section.Unsigned(function);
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
