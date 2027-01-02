// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class ModulePatcher(IAppendedDataWriter data) : IModulePatcher
{
    private const byte TypeSection = 1, FunctionSection = 3, CodeSection = 10, DataSection = 11;

    private readonly IAppendedDataWriter _data = data ?? throw new ArgumentNullException(nameof(data));

    public byte[]? Patch(byte[] application, ModulePatch patch)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(patch);
        if (Read(application) is not { } parsed || patch.Bodies.Keys.Any(position => (uint)position >= (uint)parsed.Bodies.Count)) return null;
        if (!patch.Functions.IsEmpty && parsed.Functions.Count == 0)
            throw WasmMergeRead.Invalid("a hot-reload build needs a module that defines functions");
        var (types, indices) = Types(parsed, patch);
        var segments = patch.Data.IsEmpty ? null : _data.Write(parsed, patch.Data).ToArray();
        var output = new ModulePieces();
        output.Add(application.AsMemory(0, WasmBinaryFormat.Header.Length));
        var at = WasmBinaryFormat.Header.Length;
        while (at < application.Length)
        {
            var section = at;
            var id = WasmMergeRead.Byte(application, ref at);
            var size = (int)WasmMergeRead.Unsigned(application, ref at);
            var payload = application.AsMemory(at, size);
            at += size;
            if (id == TypeSection && types.Count > 0) output.Section(id, Extended(payload, types.Count, types));
            else if (id == FunctionSection && indices.Length > 0) output.Section(id, Extended(payload, indices.Length, indices.Select(Encoded)));
            else if (id == CodeSection) output.Section(id, Code(parsed, at - size, at, patch));
            else if (id == DataSection && segments is not null)
            {
                output.Section(id, Extended(payload, patch.Data.Length, [segments]));
                segments = null;
            }
            else output.Add(application.AsMemory(section, at - section));
        }
        // Data is the last section but custom ones, which stand anywhere.
        if (segments is not null) output.Section(DataSection, Extended(new byte[] { 0 }, patch.Data.Length, [segments]));
        return output.ToArray();
    }

    private static WasmMergeModule? Read(byte[] module)
    {
        try
        {
            return WasmMergeModule.Parse(new WasmMergeInput("application", module));
        }
        catch (CompilerException)
        {
            return null;
        }
    }

    // The types the module lacks, and each function's by its index then.
    private static (List<byte[]> Added, uint[] Types) Types(WasmMergeModule module, ModulePatch patch)
    {
        if (patch.Functions.IsEmpty) return ([], []);
        var indices = new Dictionary<string, uint>(StringComparer.Ordinal);
        for (var type = 0; type < module.Types.Count; type++)
            indices.TryAdd(Convert.ToHexString(module.Bytes, module.Types[type].Start, module.Types[type].Length), (uint)type);
        var added = new List<byte[]>(patch.CallTypes);
        foreach (var (position, type) in patch.CallTypes.Index()) indices.Add(Convert.ToHexString(type), (uint)(module.Types.Count + position));
        var types = patch.Functions.Select(function =>
        {
            var key = Convert.ToHexString(function.Type);
            if (indices.TryGetValue(key, out var index)) return index;
            added.Add(function.Type);
            return indices[key] = (uint)(module.Types.Count + added.Count - 1);
        }).ToArray();
        return (added, types);
    }

    private static ModulePieces Extended(ReadOnlyMemory<byte> payload, int count, IEnumerable<byte[]> entries)
    {
        var at = 0;
        var section = new ModulePieces();
        section.Unsigned(WasmMergeRead.Unsigned(payload.Span, ref at) + (uint)count);
        section.Add(payload[at..]);
        foreach (var entry in entries) section.Add(entry);
        return section;
    }

    // The payload is from at to end.
    private static ModulePieces Code(WasmMergeModule module, int at, int end, ModulePatch patch)
    {
        WasmMergeRead.Unsigned(module.Bytes, ref at);
        var first = at;
        var section = new ModulePieces();
        section.Unsigned((uint)(module.Bodies.Count + patch.Functions.Length));
        foreach (var (position, body) in patch.Bodies.OrderBy(static body => body.Key))
        {
            // A body's length stands before it, after the body before.
            var length = position == 0 ? first : End(module.Bodies[position - 1]);
            section.Add(module.Bytes.AsMemory(at, length - at));
            Body(section, body);
            at = End(module.Bodies[position]);
        }
        section.Add(module.Bytes.AsMemory(at, end - at));
        foreach (var function in patch.Functions) Body(section, function.Body);
        return section;
    }

    private static int End(WasmMergeRange body) => body.Start + body.Length;

    private static void Body(ModulePieces section, byte[] body)
    {
        section.Unsigned((uint)body.Length);
        section.Add(body);
    }

    private static byte[] Encoded(uint value)
    {
        var bytes = new WasmMergeSink();
        bytes.Unsigned(value);
        return bytes.ToArray();
    }
}
