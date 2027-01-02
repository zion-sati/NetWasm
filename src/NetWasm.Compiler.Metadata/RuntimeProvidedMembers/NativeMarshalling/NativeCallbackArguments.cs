// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// One argument of a delegate type's native callback: converted to a managed value before Invoke is called, loaded for the
// call, and, by reference, converted back into native memory after it.
internal static class NativeCallbackArguments
{
    private static readonly CliTypeIdentity Pointer = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);

    public static NativeArgumentStreams Scalar(int argument, NativeScalarForm form, NativeScalarConversions conversions) =>
        new([], [], [Argument(argument), .. conversions.ToManaged(form)], [], []);

    // The memory is native code's: Invoke gets the address of a managed copy.
    public static NativeArgumentStreams ScalarByReference(int argument, CliTypeIdentity type, NativeScalarForm form, bool isIn,
        bool isOut, NativeScalarConversions conversions)
    {
        var managed = new CilBodyLocal(type);
        var native = new CilOperand.TypeIdentity(form.Native);
        return new(
            Locals: [managed],
            Marshal: isIn
                ? [Argument(argument), Op(CilOperation.LoadObject, native), .. conversions.ToManaged(form), Store(managed)]
                : [Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Store(managed)],
            Load: [Address(managed)],
            Unmarshal: isOut
                ? [Argument(argument), Load(managed), .. conversions.ToNative(form), Op(CilOperation.StoreObject, native)]
                : [],
            Cleanup: []);
    }

    // The text stays native code's: it is read, not freed. A null pointer is a null string.
    public static NativeArgumentStreams String(int argument, NativeStringForm form, NativeMarshallingMembers members) =>
        new([], [], [Argument(argument), Call(form == NativeStringForm.Utf8 ? members.PtrToStringUtf8 : members.PtrToStringUtf16)], [], []);

    // The address of a pointer to native code's text: Invoke gets the address of a string. The text that went in is freed
    // when the string that comes out replaces it, as desktop .NET frees it.
    public static NativeArgumentStreams StringByReference(int argument, NativeStringForm form, bool isIn, bool isOut,
        NativeMarshallingMembers members)
    {
        var pointer = new CilOperand.TypeIdentity(Pointer);
        var managed = new CilBodyLocal(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));
        var utf8 = form == NativeStringForm.Utf8;
        ImmutableArray<CilBodyElement> native = [Argument(argument), Op(CilOperation.LoadObject, pointer)];
        return new(
            Locals: [managed],
            Marshal: isIn
                ? [.. native, Call(utf8 ? members.PtrToStringUtf8 : members.PtrToStringUtf16), Store(managed)]
                : [Op(CilOperation.LoadNull), Store(managed)],
            Load: [Address(managed)],
            Unmarshal: isOut
                ?
                [
                    .. isIn ? [.. native, Call(members.FreeNative)] : ImmutableArray<CilBodyElement>.Empty,
                    Argument(argument), Load(managed), Call(utf8 ? members.StringToUtf8 : members.StringToUtf16),
                    Op(CilOperation.StoreObject, pointer),
                ]
                : [],
            Cleanup: []);
    }

    public static NativeArgumentStreams Delegate(int argument, CliTypeIdentity type, NativeMarshallingMembers members)
    {
        var managed = new CilBodyLocal(type);
        return new([managed], NativeDelegateConversions.ToManaged(type, [Argument(argument)], managed, members), [Load(managed)], [], []);
    }

    public static NativeArgumentStreams DelegateByReference(int argument, CliTypeIdentity type, bool isIn, bool isOut,
        NativeMarshallingMembers members)
    {
        var pointer = new CilOperand.TypeIdentity(Pointer);
        var native = new CilBodyLocal(Pointer);
        var managed = new CilBodyLocal(type);
        return new(
            Locals: [native, managed],
            Marshal: isIn
                ?
                [
                    Argument(argument), Op(CilOperation.LoadObject, pointer), Store(native),
                    .. NativeDelegateConversions.ToManaged(type, [Load(native)], managed, members),
                ]
                : [Op(CilOperation.LoadNull), Store(managed)],
            Load: [Address(managed)],
            Unmarshal: isOut
                ?
                [
                    .. NativeDelegateConversions.ToNative(type, [Load(managed)], native, members),
                    Argument(argument), Load(native), Op(CilOperation.StoreObject, pointer),
                ]
                : [],
            Cleanup: []);
    }

    // Native code passes a struct as its single scalar or as the address of its native copy.
    public static NativeArgumentStreams Struct(int argument, CliTypeIdentity type, INativeStructCopier copier, CliTypeIdentity native,
        bool byReference, bool isIn, bool isOut)
    {
        var buffer = new CilBodyLocal(Pointer);
        var managed = new CilBodyLocal(type);
        ImmutableArray<CilBodyElement> address = [Address(managed)];
        ImmutableArray<CilBodyElement> locate = native.Equals(Pointer)
            ? [Argument(argument), Store(buffer)]
            :
            [
                .. NativeStructBuffer.Allocate(buffer, copier.NativeSize, zero: false),
                Load(buffer), Argument(argument), Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(native)),
            ];
        return new(
            Locals: [buffer, managed],
            Marshal:
            [
                .. locate,
                .. address, Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(type)),
                .. isIn || !byReference ? copier.Copy(address, buffer, NativeCopyDirection.ToManaged) : [],
            ],
            Load: byReference ? address : [Load(managed)],
            // The strings that went in are replaced, so freed, as desktop .NET frees them; an out struct's memory holds none.
            Unmarshal: byReference && isOut
                ? [.. isIn ? copier.Strings.Free(buffer) : [], .. copier.Copy(address, buffer, NativeCopyDirection.ToNative)]
                : [],
            Cleanup: []);
    }
}
