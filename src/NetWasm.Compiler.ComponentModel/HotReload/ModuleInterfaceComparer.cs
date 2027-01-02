// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class ModuleInterfaceComparer : IModuleInterfaceComparer
{
    public string? Difference(byte[] running, byte[] compiled, ImmutableDictionary<int, int> functions)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(compiled);
        ArgumentNullException.ThrowIfNull(functions);
        var before = WasmMergeModule.Parse(new WasmMergeInput("running", running));
        var after = WasmMergeModule.Parse(new WasmMergeInput("compiled", compiled));
        if (!Imports(before).SequenceEqual(Imports(after), StringComparer.Ordinal)) return "imports" + Named(ImportNames(before), ImportNames(after));
        if (!Storage(before).SequenceEqual(Storage(after), StringComparer.Ordinal)) return "memories, tables, globals or tags";
        if (!Entries(before, static index => index).SetEquals(Entries(after, index => functions.GetValueOrDefault((int)index, (int)index))))
            return "exports" + Named(before.Exports.Select(static export => export.Name), after.Exports.Select(static export => export.Name));
        return Signatures(before, after, functions) ? null : "signatures";
    }

    // Whether each function both modules have takes and returns the same.
    private static bool Signatures(WasmMergeModule before, WasmMergeModule after, ImmutableDictionary<int, int> functions)
    {
        var imported = before.ImportsOfKind[WasmMergeModule.FunctionKind].Count;
        var (was, now) = (Types(before), Types(after));
        for (var position = 0; position < after.Functions.Count; position++)
        {
            var place = functions[imported + position] - imported;
            if (place < before.Functions.Count && was[before.Functions[place]] != now[after.Functions[position]]) return false;
        }
        return true;
    }

    private static string[] Types(WasmMergeModule module) => [.. module.Types.Select(type => Bytes(module, type))];

    private static IEnumerable<string> Imports(WasmMergeModule module) => module.Imports.Select(import =>
        $"{import.Module}\u0001{import.Name}\u0001{import.Kind}\u0001" + (import.Kind is WasmMergeModule.FunctionKind or WasmMergeModule.TagKind
            ? Bytes(module, module.Types[(int)import.Type])
            : Bytes(module, import.Descriptor)));

    private static IEnumerable<string> Storage(WasmMergeModule module) => module.Memories.Select(memory => "memory " + Bytes(module, memory))
        .Concat(module.Tables.Select(table => "table " + Bytes(module, table)))
        .Concat(module.Globals.Select(global => "global " + Bytes(module, global.Type)))
        .Concat(module.Tags.Select(tag => "tag " + Bytes(module, module.Types[(int)tag])));

    // The exports, and the function an engine starts with.
    private static HashSet<string> Entries(WasmMergeModule module, Func<uint, long> function) => module.Exports
        .Select(export => $"{export.Name}\u0001{export.Kind}\u0001" + Number(export.Kind == WasmMergeModule.FunctionKind ? function(export.Index) : export.Index))
        .Append("start " + (module.Start is { } start ? Number(function(start)) : "none")).ToHashSet(StringComparer.Ordinal);

    private static IEnumerable<string> ImportNames(WasmMergeModule module) => module.Imports.Select(static import => $"{import.Module}.{import.Name}");

    // Those only one of the modules has; none where they differ in kind, type or order.
    private static string Named(IEnumerable<string> before, IEnumerable<string> after)
    {
        var names = before.ToHashSet(StringComparer.Ordinal);
        names.SymmetricExceptWith(after);
        return names.Count == 0 ? "" : $" ({string.Join(", ", names.Order(StringComparer.Ordinal))})";
    }

    private static string Number(long index) => index.ToString(CultureInfo.InvariantCulture);

    private static string Bytes(WasmMergeModule module, WasmMergeRange range) => Convert.ToHexString(module.Bytes, range.Start, range.Length);
}
