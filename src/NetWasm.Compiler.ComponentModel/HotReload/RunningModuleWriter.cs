// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class RunningModuleWriter(IModuleDataAppender data) : IRunningModuleWriter
{
    private const byte TypeSection = 1, FunctionSection = 3, CodeSection = 10;

    private readonly IModuleDataAppender _data = data ?? throw new ArgumentNullException(nameof(data));

    public RunningModule Write(RunningModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var running = WasmMergeModule.Parse(new WasmMergeInput("running", request.Running));
        var compiled = WasmMergeModule.Parse(new WasmMergeInput("compiled", request.Compiled));
        var imported = running.ImportsOfKind[WasmMergeModule.FunctionKind].Count;
        var (types, addedTypes, ownTypes) = Types(running, compiled);
        var functions = Functions(compiled, imported, request.Functions);
        var changed = Changed(running, compiled, imported, WasmMergeIndices.None with { Types = types, Functions = functions },
            WasmMergeIndices.None with { Types = ownTypes });
        var added = changed.Keys.Where(position => position >= running.Bodies.Count).ToArray();
        for (var position = 0; position < added.Length; position++)
        {
            if (added[position] != running.Bodies.Count + position)
                throw WasmMergeRead.Invalid("the functions an edit adds do not follow the running module's");
        }

        var output = new WasmMergeSink(running.Bytes.Length + running.Bytes.Length / 8);
        output.Write(WasmBinaryFormat.Header);
        var at = WasmBinaryFormat.Header.Length;
        while (at < running.Bytes.Length)
        {
            var section = at;
            var id = WasmMergeRead.Byte(running.Bytes, ref at);
            var size = (int)WasmMergeRead.Unsigned(running.Bytes, ref at);
            var payload = at;
            at += size;
            if (id == TypeSection) output.Section(id, Extended(running.Bytes, payload, size, addedTypes));
            else if (id == FunctionSection)
                output.Section(id, Extended(running.Bytes, payload, size, [.. added.Select(position => Encoded(changed[position].Type))]));
            else if (id == CodeSection) output.Section(id, Code(running, changed, added.Length));
            else output.Write(running.Bytes.AsSpan(section, at - section));
        }
        return new(_data.Append(output.ToArray(), request.Data), [.. changed.Keys.Select(position => position + imported)]);
    }

    // The running module's index of each compiled type, the types it lacks, which follow its own, and its index of each of its
    // own: it may have a type more than once, and the first stands for all.
    private static (int[] Indices, ImmutableArray<byte[]> Added, int[] Own) Types(WasmMergeModule running, WasmMergeModule compiled)
    {
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        var own = new int[running.Types.Count];
        for (var type = 0; type < own.Length; type++)
        {
            var key = Convert.ToHexString(Bytes(running, running.Types[type]));
            indices.TryAdd(key, type);
            own[type] = indices[key];
        }

        var added = ImmutableArray.CreateBuilder<byte[]>();
        var types = compiled.Types.Select(type =>
        {
            var key = Convert.ToHexString(Bytes(compiled, type));
            if (indices.TryGetValue(key, out var index)) return index;
            added.Add(Bytes(compiled, type).ToArray());
            return indices[key] = running.Types.Count + added.Count - 1;
        }).ToArray();
        return (types, added.ToImmutable(), own);
    }

    // Both modules import the same functions, which take the first indices.
    private static int[] Functions(WasmMergeModule compiled, int imported, ImmutableDictionary<int, int> functions) =>
        [.. Enumerable.Range(0, imported + compiled.Bodies.Count).Select(index => index < imported ? index : functions[index])];

    // The bodies that differ from the running module's, by their position among its defined functions. A running body names the
    // types it was compiled with, any of several equal ones, so one with other bytes is compared again by the types themselves.
    private static SortedDictionary<int, (uint Type, byte[] Body)> Changed(WasmMergeModule running, WasmMergeModule compiled, int imported,
        WasmMergeIndices indices, WasmMergeIndices own)
    {
        var bodies = compiled.Bodies.AsParallel().AsOrdered().Select(body => Renumbered(compiled, body, indices)).ToArray();
        var changed = new SortedDictionary<int, (uint, byte[])>();
        for (var body = 0; body < bodies.Length; body++)
        {
            var position = indices.Functions![imported + body] - imported;
            if (position >= running.Bodies.Count || !bodies[body].AsSpan().SequenceEqual(Bytes(running, running.Bodies[position])) &&
                !bodies[body].AsSpan().SequenceEqual(Renumbered(running, running.Bodies[position], own)))
                changed.Add(position, ((uint)indices.Types![compiled.Functions[body]], bodies[body]));
        }
        return changed;
    }

    private static byte[] Renumbered(WasmMergeModule module, WasmMergeRange body, WasmMergeIndices indices)
    {
        var sink = new WasmMergeSink(body.Length + 16);
        WasmExpressionRemapper.Body(module.Bytes, body.Start, body.Length, indices, sink);
        return sink.ToArray();
    }

    private static WasmMergeSink Extended(byte[] module, int payload, int size, ImmutableArray<byte[]> added)
    {
        var section = new WasmMergeSink(size + 64);
        var end = payload + size;
        section.Unsigned(WasmMergeRead.Unsigned(module, ref payload) + (uint)added.Length);
        section.Write(module.AsSpan(payload, end - payload));
        foreach (var entry in added) section.Write(entry);
        return section;
    }

    private static byte[] Encoded(uint value)
    {
        var sink = new WasmMergeSink(5);
        sink.Unsigned(value);
        return sink.ToArray();
    }

    private static WasmMergeSink Code(WasmMergeModule running, SortedDictionary<int, (uint Type, byte[] Body)> changed, int added)
    {
        var section = new WasmMergeSink(running.Bytes.Length);
        var count = running.Bodies.Count + added;
        section.Unsigned((uint)count);
        for (var position = 0; position < count; position++)
        {
            var body = changed.TryGetValue(position, out var written) ? written.Body : Bytes(running, running.Bodies[position]);
            section.Unsigned((uint)body.Length);
            section.Write(body);
        }
        return section;
    }

    private static ReadOnlySpan<byte> Bytes(WasmMergeModule module, WasmMergeRange range) => module.Bytes.AsSpan(range.Start, range.Length);
}
