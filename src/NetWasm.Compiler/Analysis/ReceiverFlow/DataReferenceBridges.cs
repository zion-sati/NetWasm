// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The bridges between memory and the program's data references location (FlowNodeKey.DataReferences), which holds
// every reference the program may hold as data (RECEIVER_TYPE_FLOW_DESIGN.md, 11.6). Memory read as data gives the
// location its references; memory written as data takes what the location holds, whatever class each object is, and
// each reference node that takes it is trusted to hold its declared type, as Unsafe.As<T>(object)'s result is
// (ReceiverFlowEngine's re-typings, docs/spec-deviations.md): claimed only for the report. A class's or struct's references are its reference fields' nodes, a location's its
// node; an element of
// an array of references has none, so reading one as data gives the location anything of its type, and what is
// written there is read as anything of its type already. Each is bridged once each way.
internal sealed class DataReferenceBridges(
    ReceiverFlowGraph graph,
    IReceiverFlowFieldLayouts layouts,
    Action<CliTypeIdentity, FlowNodeKey> claimed)
{
    private const string ElementCause = "array element read as data";

    private readonly ReceiverFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly IReceiverFlowFieldLayouts _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly Action<CliTypeIdentity, FlowNodeKey> _claimed = claimed ?? throw new ArgumentNullException(nameof(claimed));
    private readonly HashSet<(CliTypeIdentity Type, bool Write)> _types = [];
    private readonly HashSet<(FlowNodeKey Location, bool Write)> _locations = [];
    private readonly HashSet<CliTypeIdentity> _claims = [];

    private int Data => _graph.Id(FlowNodeKey.DataReferences);

    internal void Retyped(MemoryRetyping retyping)
    {
        ArgumentNullException.ThrowIfNull(retyping);
        var (memory, accessed) = (retyping.Memory, retyping.As is { IsValueType: true } value ? value : null);
        // A value type accessed as another that both hold references: the views give each other's fields anything of
        // their own types (11.3). Only where one side holds none do the references live as data.
        if (!retyping.Block && accessed is not null && memory.Type.IsValueType && HoldsReferences(accessed) &&
            HoldsReferences(memory.Type))
        {
            return;
        }
        if (accessed is not null) Fields(accessed, write: !retyping.Write);
        if (memory.Location is not null) Location(memory, retyping.Write);
        else if (IsReference(memory.Type)) Element(memory.Type, retyping.Write);
        else Fields(memory.Type, retyping.Write);
    }

    // Data read as a reference of the type, recorded for the report.
    internal void Claimed(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_claims.Add(type)) _claimed(type, FlowNodeKey.DataReferences);
    }

    private void Location(AddressMemory memory, bool write)
    {
        if (!_locations.Add((memory.Location!.Value, write))) return;
        if (write)
        {
            _graph.AddEdge(Data, _graph.Id(memory.Location.Value, memory.Type), []);
            Claimed(memory.Type);
            return;
        }
        foreach (var read in memory.Reads) _graph.AddEdge(_graph.Id(read), Data, []);
    }

    // What is written to an element of an array of references is read there as anything of its type already.
    private void Element(CliTypeIdentity type, bool write)
    {
        if (!write && _types.Add((type, false))) _graph.AddTop(Data, FlowBound.Of(type, ElementCause));
    }

    private void Fields(CliTypeIdentity type, bool write)
    {
        if (!_types.Add((type, write))) return;
        foreach (var (node, fieldType) in _layouts.ReferenceFields(type))
        {
            if (!write)
            {
                _graph.AddEdge(_graph.Id(node, fieldType), Data, []);
                continue;
            }
            _graph.AddEdge(Data, _graph.Id(node, fieldType), []);
            Claimed(fieldType);
        }
    }

    // Whether the memory of a value of the type holds a reference: an array's elements, or a class's or struct's
    // fields. A string's characters hold none.
    private bool HoldsReferences(CliTypeIdentity type) =>
        type is { Shape: CliTypeShape.SzArray or CliTypeShape.Array, ElementType.IsValueType: false } ||
        !_layouts.ReferenceFields(FlowReferents.Exposed(type)).IsEmpty;

    private static bool IsReference(CliTypeIdentity type) => type.StackKind == CliValueKind.ManagedReference;
}
