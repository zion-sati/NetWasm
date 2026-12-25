// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>
/// Makes a module one that patches can replace the functions of, renumbering nothing: every function keeps its index,
/// which is also its slot in an exported table that can grow. An export or the start function that names a slotted
/// function names a forwarder instead, added after every other function.
/// </summary>
internal sealed class FunctionSlotWriter(
    IFunctionSlotPlanner planner,
    ISlottedCallRewriter calls,
    ISlotForwarderWriter forwarders) : IFunctionSlotWriter
{
    private const byte FunctionKind = 0, TableKind = 1, MemoryKind = 2, GlobalKind = 3, TagKind = 4;
    private const byte FunctionSection = 3, TableSection = 4, ExportSection = 7, StartSection = 8, ElementSection = 9, CodeSection = 10;
    private const byte FunctionReference = 0x70, NoMaximum = 0x00, ActiveInTable = 0x02, I32Constant = 0x41, End = 0x0b,
        FunctionElements = 0x00;

    private readonly IFunctionSlotPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly ISlottedCallRewriter _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ISlotForwarderWriter _forwarders = forwarders ?? throw new ArgumentNullException(nameof(forwarders));

    public byte[] Write(FunctionSlotRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Module);
        var bytes = request.Module;
        var module = WasmMergeModule.Parse(new WasmMergeInput("application", bytes));
        var plan = _planner.Plan(module, request.SlottedFunctions, request.ReservedSlots);
        var output = new WasmMergeSink(bytes.Length + bytes.Length / 4);
        output.Write(WasmBinaryFormat.Header);
        // The sections every slotted module has, written before the first that follows them where the module has none.
        var added = new Queue<byte>([TableSection, ExportSection, ElementSection]);
        var at = WasmBinaryFormat.Header.Length;
        while (at < bytes.Length)
        {
            var section = at;
            var id = WasmMergeRead.Byte(bytes, ref at);
            var size = (int)WasmMergeRead.Unsigned(bytes, ref at);
            var payload = at;
            at += size;
            while (id != 0 && added.TryPeek(out var next) && Order(next) < Order(id)) WriteAdded(added.Dequeue());
            if (added.TryPeek(out var own) && own == id) WriteAdded(added.Dequeue());
            else if (id == FunctionSection) output.Section(id, Functions(plan, bytes, payload, size));
            else if (id == StartSection) output.Section(id, Start(module, plan));
            else if (id == CodeSection) output.Section(id, Code(module, plan));
            else output.Write(bytes.AsSpan(section, at - section));
        }
        while (added.TryDequeue(out var last)) WriteAdded(last);
        return output.ToArray();

        void WriteAdded(byte id) => output.Section(id, id switch
        {
            TableSection => Tables(module, plan),
            ExportSection => Exports(module, plan),
            _ => Elements(plan),
        });
    }

    // Where a section goes among the others: the tag section (13) sits between memory and global, data count (12)
    // between element and code.
    private static int Order(byte id) => id switch
    {
        13 => 55,
        12 => 95,
        _ => id * 10,
    };

    private static WasmMergeSink Functions(FunctionSlotPlan plan, byte[] bytes, int payload, int size)
    {
        var section = new WasmMergeSink(size + 16);
        var end = payload + size;
        section.Unsigned(WasmMergeRead.Unsigned(bytes, ref payload) + (uint)plan.Forwarders.Count);
        section.Write(bytes.AsSpan(payload, end - payload));
        foreach (var function in plan.Forwarders.Keys) section.Unsigned(plan.Calls.Types[function]);
        return section;
    }

    private static WasmMergeSink Tables(WasmMergeModule module, FunctionSlotPlan plan)
    {
        var section = new WasmMergeSink();
        section.Unsigned((uint)module.Tables.Count + 1);
        foreach (var table in module.Tables) section.Write(module.Bytes.AsSpan(table.Start, table.Length));
        section.Byte(FunctionReference);
        section.Byte(NoMaximum);
        section.Unsigned(plan.Slots);
        return section;
    }

    private static WasmMergeSink Exports(WasmMergeModule module, FunctionSlotPlan plan)
    {
        var tags = module.ImportsOfKind[TagKind].Count + module.Tags.Count;
        var globals = module.ImportsOfKind[GlobalKind].Count + module.Globals.Count;
        var section = new WasmMergeSink();
        section.Unsigned((uint)(module.Exports.Count + 2 + tags + globals));
        foreach (var export in module.Exports)
            Export(export.Name, export.Kind, export.Kind == FunctionKind ? Entered(plan, export.Index) : export.Index);
        Export(HotReloadExports.Table, TableKind, plan.Calls.Table);
        Export(HotReloadExports.Memory, MemoryKind, 0);
        for (var tag = 0; tag < tags; tag++) Export(Numbered(HotReloadExports.Tag, tag), TagKind, (uint)tag);
        for (var global = 0; global < globals; global++) Export(Numbered(HotReloadExports.Global, global), GlobalKind, (uint)global);
        return section;

        void Export(string name, byte kind, uint index)
        {
            section.Name(name);
            section.Byte(kind);
            section.Unsigned(index);
        }
    }

    // What a host enters the function through: its forwarder, or itself when no patch replaces it.
    private static uint Entered(FunctionSlotPlan plan, uint function) => plan.Forwarders.GetValueOrDefault(function, function);

    private static string Numbered(string name, int index) => name + index.ToString(CultureInfo.InvariantCulture);

    private static WasmMergeSink Start(WasmMergeModule module, FunctionSlotPlan plan)
    {
        var section = new WasmMergeSink();
        section.Unsigned(Entered(plan, module.Start!.Value));
        return section;
    }

    // One segment, which fills the table as the module is instantiated: every function at its own index. The module has
    // none of its own (IFunctionSlotPlanner).
    private static WasmMergeSink Elements(FunctionSlotPlan plan)
    {
        var section = new WasmMergeSink();
        section.Unsigned(1);
        section.Unsigned(ActiveInTable);
        section.Unsigned(plan.Calls.Table);
        section.Byte(I32Constant);
        section.Signed(0);
        section.Byte(End);
        section.Byte(FunctionElements);
        section.Unsigned(plan.Functions);
        for (var function = 0u; function < plan.Functions; function++) section.Unsigned(function);
        return section;
    }

    private WasmMergeSink Code(WasmMergeModule module, FunctionSlotPlan plan)
    {
        var section = new WasmMergeSink(module.Bytes.Length);
        section.Unsigned((uint)(module.Bodies.Count + plan.Forwarders.Count));
        foreach (var body in module.Bodies) _calls.Rewrite(module.Bytes, body, plan.Calls, section);
        foreach (var function in plan.Forwarders.Keys) _forwarders.Write(module, function, plan.Calls, section);
        return section;
    }
}
