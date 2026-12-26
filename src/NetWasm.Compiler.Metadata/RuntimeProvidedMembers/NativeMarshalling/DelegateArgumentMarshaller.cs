// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// A delegate passed to native code as the pointer Marshal.GetFunctionPointerForDelegate gives it, as desktop .NET passes one. It is
// kept alive until the call returns; native code that calls it later needs the program to keep it.
internal static class DelegateArgumentMarshaller
{
    public static NativeArgumentStreams Plan(int argument, CliTypeIdentity type, NativeMarshallingMembers members)
    {
        var native = new CilBodyLocal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
        return new(
            Locals: [native],
            Marshal: NativeDelegateConversions.ToNative(type, [Argument(argument)], native, members),
            Load: [Load(native)],
            Unmarshal: [Argument(argument), Call(members.KeepAlive)],
            Cleanup: []);
    }

    // The function gets the address of a pointer. What it leaves there becomes the caller's delegate, but a null pointer keeps
    // the one that went in, as on desktop .NET. That one stays alive during the call, also when the function replaces it.
    public static NativeArgumentStreams PlanByReference(int argument, CliTypeIdentity type, bool isIn, bool isOut, NativeMarshallingMembers members)
    {
        var native = new CilBodyLocal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
        var before = new CilBodyLocal(type);
        var after = new CilBodyLocal(type);
        return new(
            Locals: [native, before, after],
            Marshal: isIn
                ?
                [
                    Argument(argument), Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(type)), Store(before),
                    .. NativeDelegateConversions.ToNative(type, [Load(before)], native, members),
                ]
                : [Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Op(CilOperation.ConvertNativeInt), Store(native)],
            Load: [Address(native)],
            Unmarshal:
            [
                .. isOut
                    ?
                    [
                        .. NativeDelegateConversions.ToManaged(type, [Load(native)], after, isIn ? Load(before) : Op(CilOperation.LoadNull), members),
                        Argument(argument), Load(after), Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(type)),
                    ]
                    : (CilBodyElement[])[],
                .. isIn ? [Load(before), Call(members.KeepAlive)] : (CilBodyElement[])[],
            ],
            Cleanup: []);
    }
}
