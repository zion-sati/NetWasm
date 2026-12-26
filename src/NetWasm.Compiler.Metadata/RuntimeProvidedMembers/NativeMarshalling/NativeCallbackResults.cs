// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The result of a delegate type's native callback: what Invoke returned, converted for native code.
internal static class NativeCallbackResults
{
    private static readonly CliTypeIdentity Pointer = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);

    public static NativeResultStreams Scalar(NativeScalarForm form, NativeScalarConversions conversions)
    {
        var result = new CilBodyLocal(form.Native);
        return new([result], [], [.. conversions.ToNative(form), Store(result)], [Load(result)]);
    }

    // Native code owns the text and frees it with free, as Marshal.FreeCoTaskMem does.
    public static NativeResultStreams String(NativeStringForm form, NativeMarshallingMembers members)
    {
        var result = new CilBodyLocal(Pointer);
        return new([result], [],
            [Call(form == NativeStringForm.Utf8 ? members.StringToUtf8 : members.StringToUtf16), Store(result)], [Load(result)]);
    }

    // Native code that keeps the pointer needs the program to keep the delegate.
    public static NativeResultStreams Delegate(CliTypeIdentity type, NativeMarshallingMembers members)
    {
        var native = new CilBodyLocal(Pointer);
        var managed = new CilBodyLocal(type);
        return new([native, managed], [],
            [Store(managed), .. NativeDelegateConversions.ToNative(type, [Load(managed)], native, members)], [Load(native)]);
    }

    // As its single scalar, or with none into the memory whose address native code passes first.
    public static NativeResultStreams Struct(CliTypeIdentity type, INativeStructCopier copier, CliTypeIdentity? scalar)
    {
        var buffer = new CilBodyLocal(Pointer);
        var managed = new CilBodyLocal(type);
        return new(
            Locals: [buffer, managed],
            Prepare: scalar is null
                ? [Argument(0), Store(buffer)]
                : NativeStructBuffer.Allocate(buffer, copier.NativeSize, zero: true),
            Store: [Store(managed), .. copier.Copy([Address(managed)], buffer, NativeCopyDirection.ToNative)],
            Load: scalar is null ? [] : [Load(buffer), Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(scalar))]);
    }
}
