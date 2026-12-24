// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// The kinds of types the lowering tells apart.
internal static class RuntimeAsyncTypes
{
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);

    // Whether the awaited value is a value task, or a configured one.
    public static bool IsValueTaskShape(CliTypeIdentity awaited) =>
        IsValueTask(awaited) || DefinitionName(awaited) is
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable" or
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable`1";

    public static bool IsValueTask(CliTypeIdentity awaited) =>
        DefinitionName(awaited) is "System.Threading.Tasks.ValueTask" or "System.Threading.Tasks.ValueTask`1";

    // A frame slot's type: the value's own without its custom modifiers, but a native int for a pointer, which no
    // generic argument can be.
    public static CliTypeIdentity Slot(CliTypeIdentity type)
    {
        type = type.Unmodified();
        return type.Shape is CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer ? NativeInt : type;
    }

    // Whether a slot can keep an object alive: anything but a primitive scalar (a struct or a type parameter may).
    public static bool HoldsReferences(CliTypeIdentity type) =>
        IsTypeParameter(type) || type.StackKind is not (CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or
            CliValueKind.F8 or CliValueKind.NativeInt or CliValueKind.V128);

    public static bool IsReference(CliTypeIdentity type) =>
        !IsTypeParameter(type) && type.StackKind == CliValueKind.ManagedReference;

    private static bool IsTypeParameter(CliTypeIdentity type) =>
        type.Shape is CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter;

    private static string? DefinitionName(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.GenericInstantiation ? type.ElementType!.FullName : type.FullName;
}
