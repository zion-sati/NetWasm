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

internal static class AddressCalls
{
    private const string Unsafe = "System.Runtime.CompilerServices.Unsafe";

    public static AddressCall Of(MethodInstanceModel callee)
    {
        var parameters = callee.Signature.ParameterSignatureTypes;
        return callee.DeclaringType.CoreLibFullName switch
        {
            Unsafe => OfUnsafe(callee),
            "System.SpanHelpers" => (callee.Definition.Name, parameters.Length) switch
            {
                ("Memmove", 3) when IsAddress(parameters[0]) && IsAddress(parameters[1]) => new(AddressCallKind.Move),
                ("ClearWithReferences" or "ClearWithoutReferences", 2) when IsAddress(parameters[0]) =>
                    new(AddressCallKind.Clear),
                _ => AddressCall.None,
            },
            "System.Buffer" => (callee.Definition.Name, parameters.Length) switch
            {
                ("Memmove" or "BulkMoveWithWriteBarrier" or "BulkMoveWithWriteBarrierBatch" or
                    "BulkMoveWithWriteBarrierInternal", 3) when IsAddress(parameters[0]) && IsAddress(parameters[1]) =>
                    new(AddressCallKind.Move),
                // MemoryCopy(source, destination, destinationSizeInBytes, sourceBytesToCopy).
                ("MemoryCopy", 4) when IsAddress(parameters[0]) && IsAddress(parameters[1]) =>
                    new(AddressCallKind.Move, Destination: 1, Source: 0),
                ("RecordReferenceWrites", 2) when IsAddress(parameters[0]) => new(AddressCallKind.Clear),
                _ => AddressCall.None,
            },
            _ => AddressCall.None,
        };
    }

    // Whether the engine leaves the view of the call's struct to its call sites (AddressCallKind.View).
    public static bool ViewsPerSite(MethodInstanceModel callee) => Of(callee).Kind == AddressCallKind.View;

    // Memory of a number or a pointer holds no reference.
    public static bool IsData(CliTypeIdentity? type) =>
        type is { IsValueType: true, Shape: CliTypeShape.Primitive or CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer };

    // A struct, whose fields are nodes of their own: not a number, pointer or generic parameter.
    public static bool IsStruct(CliTypeIdentity? type) =>
        type is { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation, ContainsGenericParameters: false };

    private static AddressCall OfUnsafe(MethodInstanceModel callee)
    {
        var arguments = callee.MethodArguments.IsDefault ? [] : callee.MethodArguments;
        var parameters = callee.Signature.ParameterSignatureTypes;
        switch (callee.Definition.Name, arguments.Length, parameters.Length)
        {
            case ("As", 2, 1):
                {
                    var (from, to) = (arguments[0], arguments[1]);
                    if (from.IsValueType && IsReference(to)) return new(AddressCallKind.DataView, to, From: from);
                    if (IsStruct(from) && IsData(to)) return new(AddressCallKind.View, from);
                    if (IsData(from) && IsStruct(to)) return new(AddressCallKind.View, to);
                    return new(AddressCallKind.Link);
                }
            case ("AsRef", 1, 1):
                return Unmodified(parameters[0]).Shape == CliTypeShape.UnmanagedPointer && IsReference(arguments[0])
                    ? new(AddressCallKind.DataView, arguments[0])
                    : new(AddressCallKind.Link);
            case ("AsPointer", 1, 1) when IsAddress(parameters[0]):
                return new(AddressCallKind.Link);
            case ("Add" or "Subtract", 1, 2) when IsAddress(parameters[0]):
                return new(AddressCallKind.Offset, arguments[0]);
            case ("AddByteOffset" or "SubtractByteOffset", 1, 2) when IsAddress(parameters[0]):
                return new(AddressCallKind.Offset);
            case ("Read" or "ReadUnaligned", 1, 1):
                return new(AddressCallKind.Read, arguments[0]);
            case ("Write" or "WriteUnaligned", 1, 2):
                return new(AddressCallKind.Write, arguments[0]);
            case ("Copy", 1, 2):
            case ("CopyBlock" or "CopyBlockUnaligned", 0, 3):
                return new(AddressCallKind.Move);
            case ("InitBlock" or "InitBlockUnaligned", 0, 3):
            case ("SkipInit", 1, 1):
                return new(AddressCallKind.Clear);
            case ("AreSame" or "ByteOffset" or "IsAddressLessThan" or "IsAddressGreaterThan" or
                "IsAddressLessThanOrEqualTo" or "IsAddressGreaterThanOrEqualTo" or "IsNullRef", 1, _):
                return new(AddressCallKind.Compare);
            default:
                return AddressCall.None;
        }
    }

    private static bool IsReference(CliTypeIdentity type) =>
        type.StackKind == CliValueKind.ManagedReference && !type.ContainsGenericParameters;

    private static bool IsAddress(CliTypeIdentity type) =>
        Unmodified(type).Shape is CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer;

    private static CliTypeIdentity Unmodified(CliTypeIdentity type)
    {
        while (type is { Shape: CliTypeShape.Modified, ElementType: { } element }) type = element;
        return type;
    }
}
