// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>Writes the merged module a layout describes.</summary>
internal sealed class WasmMergeWriter
{
    private readonly WasmMergeLayout _layout;
    private readonly WasmExportFilter? _exportFilter;
    private readonly bool _keepNames;
    private readonly WasmMergeSink _output;
    private readonly WasmMergeSink _section = new();

    public WasmMergeWriter(WasmMergeLayout layout, WasmExportFilter? exports, bool keepNames)
    {
        _layout = layout;
        _exportFilter = exports;
        _keepNames = keepNames;
        _output = new(layout.Modules.Sum(module => module.Bytes.Length) + 1024);
    }

    public byte[] Write()
    {
        _output.Write(WasmBinaryFormat.Header);
        Section(1, _layout.Types.Count, () =>
        {
            foreach (var type in _layout.Types) _section.Write(type);
        });
        Section(2, _layout.Imports.Sum(imports => imports.Count), WriteImports);
        Section(3, _layout.DefinedFunctionCount, () =>
        {
            foreach (var (module, function) in _layout.FunctionOrder)
                _section.Unsigned((uint)WasmExpressionRemapper.Mapped(_layout.TypeMaps[module], _layout.Modules[module].Functions[function]));
            if (_layout.HasStartFunction) _section.Unsigned((uint)_layout.StartType);
        });
        Section(4, _layout.Modules.Sum(module => module.Tables.Count), () => Ranges(module => module.Tables));
        Section(5, _layout.Modules.Sum(module => module.Memories.Count), () => Ranges(module => module.Memories));
        Section(13, _layout.Modules.Sum(module => module.Tags.Count), () => Each((module, index) =>
        {
            foreach (var type in module.Tags)
            {
                _section.Byte(0);
                _section.Unsigned((uint)WasmExpressionRemapper.Mapped(_layout.TypeMaps[index], type));
            }
        }));
        Section(6, _layout.Modules.Sum(module => module.Globals.Count), () => Each((module, index) =>
        {
            foreach (var (type, initializer) in module.Globals)
            {
                _section.Write(module.Bytes.AsSpan(type.Start, type.Length));
                WasmExpressionRemapper.Constant(module.Bytes, initializer, _layout.Indices[index], _section);
            }
        }));
        var exports = WasmMergeExports.Select(_layout.Modules, _exportFilter);
        Section(7, exports.Count, () =>
        {
            foreach (var (export, index) in exports) WriteExport(export, index);
        });
        if (_layout.Starts.Count > 0)
        {
            _section.Clear();
            _section.Unsigned((uint)(_layout.HasStartFunction ? _layout.FunctionCount : _layout.Starts[0]));
            _output.Section(8, _section);
        }
        Section(9, _layout.Modules.Sum(module => module.Elements.Count), () => Each((module, index) =>
        {
            foreach (var start in module.Elements) WasmMergeSegmentWriter.Element(module, _layout.Indices[index], start, _section);
        }));
        if (_layout.Modules.Any(module => module.HasDataCount))
        {
            _section.Clear();
            _section.Unsigned((uint)_layout.Modules.Sum(module => module.Data.Count));
            _output.Section(12, _section);
        }
        WriteInlineHints();
        Section(10, _layout.DefinedFunctionCount, WriteCode);
        Section(11, _layout.Modules.Sum(module => module.Data.Count), () => Each((module, index) =>
        {
            foreach (var start in module.Data) WasmMergeSegmentWriter.Data(module, _layout.Indices[index], start, _section);
        }));
        foreach (var module in _layout.Modules)
        {
            foreach (var custom in module.CustomSections)
            {
                _output.Byte(0);
                _output.Unsigned((uint)custom.Length);
                _output.Write(module.Bytes.AsSpan(custom.Start, custom.Length));
            }
        }
        if (_keepNames) WriteNames();
        return _output.ToArray();
    }

    private void Section(byte id, int count, Action entries)
    {
        if (count == 0) return;
        _section.Clear();
        _section.Unsigned((uint)count);
        entries();
        _output.Section(id, _section);
    }

    private void Each(Action<WasmMergeModule, int> action)
    {
        for (var index = 0; index < _layout.Modules.Length; index++) action(_layout.Modules[index], index);
    }

    private void Ranges(Func<WasmMergeModule, List<WasmMergeRange>> ranges) => Each((module, _) =>
    {
        foreach (var range in ranges(module)) _section.Write(module.Bytes.AsSpan(range.Start, range.Length));
    });

    // Imports by kind, so each keeps its index within its kind.
    private void WriteImports()
    {
        foreach (var imports in _layout.Imports)
        {
            foreach (var (module, import) in imports)
            {
                var entry = _layout.Modules[module].Imports[import];
                _section.Name(entry.Module);
                _section.Name(entry.Name);
                _section.Byte(entry.Kind);
                var descriptor = _layout.Modules[module].Bytes.AsSpan(entry.Descriptor.Start, entry.Descriptor.Length);
                if (entry.Kind == WasmMergeModule.TagKind) _section.Byte(descriptor[0]);
                if (entry.Kind is WasmMergeModule.FunctionKind or WasmMergeModule.TagKind)
                    _section.Unsigned((uint)WasmExpressionRemapper.Mapped(_layout.TypeMaps[module], entry.Type));
                else
                    _section.Write(descriptor);
            }
        }
    }

    private void WriteExport(WasmMergeExport export, int module)
    {
        var indices = _layout.Indices[module];
        int[][] maps = [indices.Functions!, indices.Tables!, indices.Memories!, indices.Globals!, indices.Tags!];
        _section.Name(export.Name);
        _section.Byte(export.Kind);
        _section.Unsigned((uint)WasmExpressionRemapper.Mapped(maps[export.Kind], export.Index));
    }

    // Function-level inline hints, for the merged functions, in function order.
    private void WriteInlineHints()
    {
        var hints = new SortedDictionary<int, List<(WasmMergeModule Module, WasmMergeRange Hint)>>();
        Each((module, index) =>
        {
            foreach (var (function, hint) in module.InlineHints)
            {
                var merged = WasmExpressionRemapper.Mapped(_layout.Indices[index].Functions!, function);
                if (!hints.TryGetValue(merged, out var list)) hints.Add(merged, list = []);
                list.Add((module, hint));
            }
        });
        if (hints.Count == 0) return;
        _section.Clear();
        _section.Name("binaryen.inline");
        _section.Unsigned((uint)hints.Count);
        foreach (var (function, list) in hints)
        {
            _section.Unsigned((uint)function);
            _section.Unsigned((uint)list.Count);
            foreach (var (module, hint) in list)
            {
                _section.Unsigned(0);
                _section.Unsigned((uint)hint.Length);
                _section.Write(module.Bytes.AsSpan(hint.Start, hint.Length));
            }
        }
        _output.Section(0, _section);
    }

    private void WriteCode()
    {
        var body = new WasmMergeSink(1024);
        foreach (var (module, function) in _layout.FunctionOrder)
        {
            var range = _layout.Modules[module].Bodies[function];
            body.Clear();
            WasmExpressionRemapper.Body(_layout.Modules[module].Bytes, range.Start, range.Length, _layout.Indices[module], body);
            _section.Unsigned((uint)body.Length);
            _section.Write(body.Written);
        }
        if (!_layout.HasStartFunction) return;
        body.Clear();
        body.Byte(0);
        foreach (var start in _layout.Starts)
        {
            body.Byte(0x10);
            body.Unsigned((uint)start);
        }
        body.Byte(0x0b);
        _section.Unsigned((uint)body.Length);
        _section.Write(body.Written);
    }

    // The functions' names, as a name section holding only them.
    private void WriteNames()
    {
        var names = WasmMergeFunctionNames.Of(_layout);
        if (names.Count == 0) return;
        var functions = new WasmMergeSink();
        functions.Unsigned((uint)names.Count);
        foreach (var (function, name) in names)
        {
            functions.Unsigned((uint)function);
            functions.Name(name);
        }
        _section.Clear();
        _section.Name("name");
        _section.Byte(1);
        _section.Unsigned((uint)functions.Length);
        _section.Write(functions.Written);
        _output.Section(0, _section);
    }
}
