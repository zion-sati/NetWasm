// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// A string passed by reference, as desktop .NET's string marshalers pass it: the native function receives the address of
// a local holding a pointer to a native copy, null for null. In, the caller's string is copied before the call; out, the
// string the pointer then names, which native code may have replaced or cleared, is decoded into the caller's variable.
// Whatever the pointer names after the call is freed with Marshal.FreeCoTaskMem, the C library's free.
internal static class ByReferenceStringArgumentMarshaller
{
    private static readonly CilOperand.TypeIdentity String =
        new(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));

    public static NativeArgumentStreams Plan(int argument, NativeStringForm form, bool isIn, bool isOut,
        NativeMarshallingMembers members)
    {
        var native = new CilBodyLocal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
        var utf8 = form == NativeStringForm.Utf8;
        return new(
            Locals: [native],
            Marshal: isIn
                ?
                [
                    Argument(argument), Op(CilOperation.LoadObject, String),
                    Call(utf8 ? members.StringToUtf8 : members.StringToUtf16), Store(native),
                ]
                : [],
            Load: [Address(native)],
            Unmarshal: isOut
                ?
                [
                    Argument(argument), Load(native), Call(utf8 ? members.PtrToStringUtf8 : members.PtrToStringUtf16),
                    Op(CilOperation.StoreObject, String),
                ]
                : [],
            Cleanup: [Load(native), Call(members.FreeNative)]);
    }
}
