// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// The module's own table where there is one: a server that sets its memory aside beforehand, as "wasmtime serve" does, may
// take no module that defines two. They stand behind the slots it starts with, so an empty slot of those stays empty. Native
// code that calls a wrong function pointer behind them and gives the right signature reaches one of the functions, where it
// trapped before.
// A table that others see, or whose slots or size the code itself reads or changes, stays as it is. One more needs an engine
// with reference types, and the module must not need a newer engine than before.
public sealed class WasmSharedFunctionTablePlacer(IWasmReferenceTypesReader referenceTypes) : IWasmSharedFunctionTablePlacer
{
    private const byte TableKind = 1;
    private const byte LimitsMinimumAndMaximum = 1;
    private const byte TableGet = 0x25;
    private const byte TableSet = 0x26;
    private const byte Miscellaneous = 0xfc;
    private const uint TableInit = 12;
    private const uint ElementDrop = 13;
    private const uint TableFill = 17;

    private readonly IWasmReferenceTypesReader _referenceTypes = referenceTypes ?? throw new ArgumentNullException(nameof(referenceTypes));

    public WasmSharedFunctionTable? Place(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var module = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        var tables = (uint)(module.ImportsOfKind[TableKind].Count + module.Tables.Count);
        if (tables == 0) return new(0, 0, IsModules: false);
        if (module.ImportsOfKind[TableKind].Count == 0 && !module.Exports.Any(static export => export is { Kind: TableKind, Index: 0 }) &&
            FunctionsIn(coreModule, module.Tables[0]) is { } slots && !module.Bodies.Exists(body => NamesATable(coreModule, body)))
        {
            return new(0, slots, IsModules: true);
        }
        return _referenceTypes.Needs(coreModule) ? new(tables, 0, IsModules: false) : null;
    }

    // Whether code does more with a table than to call through it.
    private static bool NamesATable(byte[] coreModule, WasmMergeRange body)
    {
        var names = false;
        WasmExpressionRemapper.Walk(coreModule, body.Start, body.Length, (offset, opcode) =>
        {
            var at = offset + 1;
            names |= opcode is TableGet or TableSet ||
                (opcode == Miscellaneous && WasmMergeRead.Unsigned(coreModule, ref at) is >= TableInit and <= TableFill and not ElementDrop);
        });
        return names;
    }

    // The slots a table of functions starts with; null for a table of another kind.
    private static uint? FunctionsIn(byte[] coreModule, WasmMergeRange table)
    {
        var at = table.Start;
        return WasmMergeRead.Byte(coreModule, ref at) == WasmSharedFunctionCode.FuncReference &&
            WasmMergeRead.Byte(coreModule, ref at) <= LimitsMinimumAndMaximum
            ? WasmMergeRead.Unsigned(coreModule, ref at)
            : null;
    }
}
