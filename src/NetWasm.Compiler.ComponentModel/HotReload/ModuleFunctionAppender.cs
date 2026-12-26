// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class ModuleFunctionAppender : IModuleFunctionAppender
{
    private const byte TypeSection = 1, FunctionSection = 3, CodeSection = 10;

    public byte[] Append(byte[] application, ImmutableArray<AppendedModuleFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(application);
        if (functions.IsEmpty) return application;
        var module = WasmMergeModule.Parse(new WasmMergeInput("application", application));
        if (module.Functions.Count == 0) throw WasmMergeRead.Invalid("a hot-reload build needs a module that defines functions");
        var (added, types) = Types(module, functions);
        var output = new WasmMergeSink(application.Length + 1024);
        output.Write(WasmBinaryFormat.Header);
        var at = WasmBinaryFormat.Header.Length;
        while (at < application.Length)
        {
            var section = at;
            var id = WasmMergeRead.Byte(application, ref at);
            var size = (int)WasmMergeRead.Unsigned(application, ref at);
            var end = at + size;
            Action<WasmMergeSink>? append = id switch
            {
                TypeSection => sink => { foreach (var type in added) sink.Write(type); }
                ,
                FunctionSection => sink => { foreach (var type in types) sink.Unsigned(type); }
                ,
                CodeSection => sink => { foreach (var function in functions) Body(function, sink); }
                ,
                _ => null,
            };
            if (append is null) output.Write(application.AsSpan(section, end - section));
            else output.Section(id, Extended(application, at, end, id == TypeSection ? added.Count : functions.Length, append));
            at = end;
        }
        return output.ToArray();
    }

    // The types the module lacks, and each function's by its index then.
    private static (List<byte[]> Added, uint[] Types) Types(WasmMergeModule module, ImmutableArray<AppendedModuleFunction> functions)
    {
        var indices = new Dictionary<string, uint>(StringComparer.Ordinal);
        for (var type = 0; type < module.Types.Count; type++)
            indices.TryAdd(Convert.ToHexString(module.Bytes, module.Types[type].Start, module.Types[type].Length), (uint)type);
        var added = new List<byte[]>();
        var types = functions.Select(function =>
        {
            var key = Convert.ToHexString(function.Type);
            if (indices.TryGetValue(key, out var index)) return index;
            added.Add(function.Type);
            return indices[key] = (uint)(module.Types.Count + added.Count - 1);
        }).ToArray();
        return (added, types);
    }

    private static WasmMergeSink Extended(byte[] application, int at, int end, int count, Action<WasmMergeSink> append)
    {
        var section = new WasmMergeSink(end - at + 256);
        section.Unsigned(WasmMergeRead.Unsigned(application, ref at) + (uint)count);
        section.Write(application.AsSpan(at, end - at));
        append(section);
        return section;
    }

    private static void Body(AppendedModuleFunction function, WasmMergeSink sink)
    {
        sink.Unsigned((uint)function.Body.Length);
        sink.Write(function.Body);
    }
}
