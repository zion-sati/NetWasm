// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The memory an address points into, as one method body tells: memory declared as a type, with the flow's node for it
// when it is a reference location the flow follows (a local's, argument's or field's node, or a by-reference variable's
// write node with its read node). A struct's reference fields are the engine's field nodes, shared by every value of
// the struct, so its memory needs no node; nor does an array element, which the flow does not follow. Misaligned
// memory is entered off the boundaries of its values (an offset by bytes, or by values of another type), so what is
// loaded, stored or moved there may take part of one value and part of the next.
internal sealed record AddressMemory(
    CliTypeIdentity Type, FlowNodeKey? Location = null, FlowNodeKey? Read = null, bool Misaligned = false)
{
    // What a load through the location reads.
    public ImmutableArray<FlowNodeKey> Reads =>
        Location is not { } location ? [] : Read is { } read ? [read, location] : [location];
}

// Where an address on the summarizer's stack points: memory it was taken from, a view site's result (whose memory is
// its argument's), what a local, parameter or join slot holds, or a constant. An address with no origin points into
// memory the body does not name.
internal abstract record AddressOrigin
{
    private AddressOrigin()
    {
    }

    public sealed record Memory(AddressMemory Value) : AddressOrigin;

    public sealed record View(int Site) : AddressOrigin;

    // An offset site's result, whose memory is its argument's, misaligned where the offset is not whole values of it.
    public sealed record Offset(int Site) : AddressOrigin;

    public sealed record Variable(int Index) : AddressOrigin;

    // A number the body names (null, or an integer constant): an address made from it alone points into no memory.
    public sealed record Constant : AddressOrigin
    {
        public static Constant Instance { get; } = new();
    }
}

// A local, parameter or join slot that holds addresses: what it holds is the union of what is stored into it.
internal readonly record struct AddressVariable(AddressVariableKind Kind, int Index, int Slot = 0);

internal enum AddressVariableKind
{
    Local,
    Parameter,
    // A block's entry slot, by block and slot.
    Join,
}

// Memory read or written as a type other than its own, so references in it move as data: the engine bridges the
// memory's references, and those of the type it is accessed as, with the program's data references location
// (DataReferenceBridges). As is null for the bytes a block copy moves. An access of a struct holding references as
// another such struct is left to the views (RECEIVER_TYPE_FLOW_DESIGN.md, 11.3); a block copy's sides are bridged
// whatever their types.
internal sealed record MemoryRetyping(AddressMemory Memory, CliTypeIdentity? As, bool Write, bool Block = false);
