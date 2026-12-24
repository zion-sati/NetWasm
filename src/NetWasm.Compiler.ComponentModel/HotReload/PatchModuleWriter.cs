// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>
/// Writes the module that patches a running hot-reload build. It imports what the build exports for patches under the
/// same names (<see cref="HotReloadExports"/>), so a host instantiates it with the running instance's exports. Its bodies
/// keep the application module's type, global and tag indices. They call every function through its slot, and the
/// element segments that fill the edited functions' slots take effect together, as the patch is instantiated. A slot past
/// the table's end is one the host adds first; the table's import names the size a patch needs.
/// </summary>
internal sealed class PatchModuleWriter(ISlottedCallRewriter calls, IStaticDataWriter data) : IPatchModuleWriter
{
    private const byte FunctionKind = 0, TableKind = 1, MemoryKind = 2, GlobalKind = 3, TagKind = 4;
    private const byte TypeSection = 1, ImportSection = 2, FunctionSection = 3, ElementSection = 9, CodeSection = 10, DataSection = 11;
    private const byte FunctionReference = 0x70, NoMaximum = 0x00, NoMaximum64 = 0x04, ExceptionTag = 0x00, ActiveInTable = 0x00,
        I32Constant = 0x41, End = 0x0b;

    private readonly ISlottedCallRewriter _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IStaticDataWriter _data = data ?? throw new ArgumentNullException(nameof(data));

    public byte[] Write(PatchModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Module);
        var module = WasmMergeModule.Parse(new WasmMergeInput("application", request.Module));
        if (module.UsesTypedReferences) throw WasmMergeRead.TypedReferences();
        if (module.HasDataCount)
            throw WasmMergeRead.Invalid("a hot-reload build needs a module that counts no data segments");
        if (module.ImportsOfKind[TableKind].Count + module.Tables.Count != 0)
            throw WasmMergeRead.Invalid("a hot-reload patch needs a module without a table of its own");
        var memory64 = SingleMemory.Of(module).Is64;
        var imported = module.ImportsOfKind[FunctionKind].Count;
        var types = FunctionTypes(module);
        if (request.Functions.Any(function => function < imported || function >= types.Count))
            throw WasmMergeRead.Invalid("a hot-reload patch names a function its module does not define");
        var output = new WasmMergeSink();
        output.Write(WasmBinaryFormat.Header);
        output.Section(TypeSection, Types(module));
        output.Section(ImportSection, Imports(module, (uint)types.Count, memory64));
        if (!request.Functions.IsEmpty)
        {
            output.Section(FunctionSection, Functions(request, types));
            output.Section(ElementSection, Elements(request));
            output.Section(CodeSection, Code(request, module, new(types, 0), imported));
        }
        if (!request.Data.IsEmpty) output.Section(DataSection, Data(request, memory64));
        return output.ToArray();
    }

    // Each function's type, imported ones first.
    private static Dictionary<uint, uint> FunctionTypes(WasmMergeModule module)
    {
        var types = new Dictionary<uint, uint>(module.ImportsOfKind[FunctionKind].Count + module.Functions.Count);
        foreach (var import in module.ImportsOfKind[FunctionKind]) types.Add((uint)types.Count, module.Imports[import].Type);
        foreach (var type in module.Functions) types.Add((uint)types.Count, type);
        return types;
    }

    private static WasmMergeSink Types(WasmMergeModule module)
    {
        var section = new WasmMergeSink();
        section.Unsigned((uint)module.Types.Count);
        foreach (var type in module.Types) section.Write(module.Bytes.AsSpan(type.Start, type.Length));
        return section;
    }

    private static WasmMergeSink Imports(WasmMergeModule module, uint functions, bool memory64)
    {
        var tags = module.ImportsOfKind[TagKind].Select(import => module.Imports[import].Type).Concat(module.Tags).ToArray();
        var globals = module.ImportsOfKind[GlobalKind].Select(import => module.Imports[import].Descriptor)
            .Concat(module.Globals.Select(static global => global.Type)).ToArray();
        var section = new WasmMergeSink();
        section.Unsigned((uint)(2 + tags.Length + globals.Length));
        Import(HotReloadExports.Table, TableKind);
        section.Byte(FunctionReference);
        section.Byte(NoMaximum);
        section.Unsigned(functions);
        Import(HotReloadExports.Memory, MemoryKind);
        section.Byte(memory64 ? NoMaximum64 : NoMaximum);
        section.Unsigned(0);
        for (var tag = 0; tag < tags.Length; tag++)
        {
            Import(Numbered(HotReloadExports.Tag, tag), TagKind);
            section.Byte(ExceptionTag);
            section.Unsigned(tags[tag]);
        }
        for (var global = 0; global < globals.Length; global++)
        {
            Import(Numbered(HotReloadExports.Global, global), GlobalKind);
            section.Write(module.Bytes.AsSpan(globals[global].Start, globals[global].Length));
        }
        return section;

        void Import(string name, byte kind)
        {
            section.Name(HotReloadExports.Module);
            section.Name(name);
            section.Byte(kind);
        }
    }

    private static string Numbered(string name, int index) => name + index.ToString(CultureInfo.InvariantCulture);

    private static WasmMergeSink Functions(PatchModuleRequest request, Dictionary<uint, uint> types)
    {
        var section = new WasmMergeSink();
        section.Unsigned((uint)request.Functions.Length);
        foreach (var function in request.Functions) section.Unsigned(types[(uint)function]);
        return section;
    }

    private static WasmMergeSink Elements(PatchModuleRequest request)
    {
        var section = new WasmMergeSink();
        section.Unsigned((uint)request.Functions.Length);
        for (var position = 0; position < request.Functions.Length; position++)
        {
            section.Unsigned(ActiveInTable);
            section.Byte(I32Constant);
            section.Signed((uint)request.Functions[position]);
            section.Byte(End);
            section.Unsigned(1);
            section.Unsigned((uint)position);
        }
        return section;
    }

    private WasmMergeSink Code(PatchModuleRequest request, WasmMergeModule module, SlottedCalls slots, int imported)
    {
        var section = new WasmMergeSink();
        section.Unsigned((uint)request.Functions.Length);
        foreach (var function in request.Functions) _calls.Rewrite(module.Bytes, module.Bodies[function - imported], slots, section);
        return section;
    }

    private WasmMergeSink Data(PatchModuleRequest request, bool memory64)
    {
        var section = new WasmMergeSink();
        section.Unsigned((uint)request.Data.Length);
        foreach (var segment in request.Data) _data.Write(segment, memory64, section);
        return section;
    }
}
