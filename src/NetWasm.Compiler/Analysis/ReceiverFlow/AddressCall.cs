// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// What a call does with the memory its address arguments point into (RECEIVER_TYPE_FLOW_DESIGN.md, 11.6). A call not
// listed uses its addresses as any call does: the summarizer counts each as a use of the memory there.
internal enum AddressCallKind
{
    None,
    // Returns an address into the memory its first argument points into, of the same or another type (Unsafe.As over
    // an address, AsRef, AsPointer).
    Link,
    // Returns an address into the memory its first argument points into, a whole number of Type values away
    // (Unsafe.Add, Subtract), or any number of bytes where Type is null (AddByteOffset, SubtractByteOffset).
    Offset,
    // Unsafe.As<TFrom, TTo> between a struct and a number or pointer, a link whose view of the struct counts where the
    // address is used other than as a typed move's or a clear's: the summarizer decides that per call site, and the
    // engine does not view the struct where it reaches the method (Type is the struct).
    View,
    // Unsafe.As<TFrom, TTo> from a value type to a reference type, or Unsafe.AsRef<T> of a pointer for a reference T:
    // memory declared as values viewed as references (Type), which is the data references location.
    DataView,
    // Reads a Type through its first argument (Unsafe.Read, ReadUnaligned).
    Read,
    // Writes its second argument, a Type, through its first (Unsafe.Write, WriteUnaligned).
    Write,
    // Copies bytes from the Source argument's memory to the Destination argument's.
    Move,
    // Writes constant bytes through its first argument, or only records that memory there was written
    // (Buffer.RecordReferenceWrites): no reference moves.
    Clear,
    // Compares or subtracts addresses: reads no memory.
    Compare,
}

// From is the type a view of data reads the memory as before the view (Unsafe.As's TFrom).
internal readonly record struct AddressCall(AddressCallKind Kind, CliTypeIdentity? Type = null, int Destination = 0, int Source = 1,
    CliTypeIdentity? From = null)
{
    public static AddressCall None { get; } = new(AddressCallKind.None);
}
