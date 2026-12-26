// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// A StringBuilder passed by value (NativeStringBuilderMarshalling): native memory of its capacity, filled with its text
// when it goes in, and the text up to the first NUL replacing the builder's when it comes out; null for null. The memory
// is freed in the stub's finally.
internal static class StringBuilderArgumentMarshaller
{
    public static NativeArgumentStreams Plan(int argument, NativeStringBuilderMethods methods, bool isIn, bool isOut,
        NativeMarshallingMembers members)
    {
        var native = new CilBodyLocal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
        return new(
            Locals: [native],
            Marshal:
            [
                Argument(argument), Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(isIn ? 1 : 0)),
                Call(methods.ToNative), Store(native),
            ],
            Load: [Load(native)],
            Unmarshal: isOut ? [Argument(argument), Load(native), Call(methods.ToManaged)] : [],
            Cleanup: [Load(native), Call(members.FreeNative)]);
    }
}
