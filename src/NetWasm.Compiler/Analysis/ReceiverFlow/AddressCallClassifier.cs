// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Reads a call as one of CoreLib's address helpers, by declaring type, name and shape.
internal sealed class AddressCallClassifier : IAddressCallClassifier
{
    private const string Unsafe = "System.Runtime.CompilerServices.Unsafe";

    public AddressCall Classify(MethodInstanceModel callee)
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
                    if (AddressedTypes.IsStruct(from) && AddressedTypes.IsData(to)) return new(AddressCallKind.View, from);
                    if (AddressedTypes.IsData(from) && AddressedTypes.IsStruct(to)) return new(AddressCallKind.View, to);
                    return new(AddressCallKind.Link);
                }
            case ("AsRef", 1, 1):
                return parameters[0].Unmodified().Shape == CliTypeShape.UnmanagedPointer && IsReference(arguments[0])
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
        type.Unmodified().Shape is CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer;
}
