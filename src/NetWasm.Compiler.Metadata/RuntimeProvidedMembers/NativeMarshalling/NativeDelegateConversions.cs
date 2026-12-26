// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The CIL that converts a delegate the first elements load to the pointer native code calls it through, and such a pointer to a
// delegate, and stores the result. A null delegate is a null pointer, and a null pointer leaves what is stored before.
internal static class NativeDelegateConversions
{
    public static ImmutableArray<CilBodyElement> ToNative(CliTypeIdentity type, ImmutableArray<CilBodyElement> load, CilBodyLocal native,
        NativeMarshallingMembers members)
    {
        var done = new CilBodyLabel();
        return
        [
            Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Op(CilOperation.ConvertNativeInt), Store(native),
            .. load, Branch(CilOperation.BranchIfFalse, done),
            .. load, Call(Of(members.DelegateToPointer, type)), Store(native),
            Mark(done),
        ];
    }

    public static ImmutableArray<CilBodyElement> ToManaged(CliTypeIdentity type, ImmutableArray<CilBodyElement> load, CilBodyLocal managed,
        NativeMarshallingMembers members) => ToManaged(type, load, managed, Op(CilOperation.LoadNull), members);

    public static ImmutableArray<CilBodyElement> ToManaged(CliTypeIdentity type, ImmutableArray<CilBodyElement> load, CilBodyLocal managed,
        CilBodyElement before, NativeMarshallingMembers members)
    {
        var done = new CilBodyLabel();
        return
        [
            before, Store(managed),
            .. load, Branch(CilOperation.BranchIfFalse, done),
            .. load, Call(Of(members.PointerToDelegate, type)), Store(managed),
            Mark(done),
        ];
    }

    // The same for the value on the stack, as a struct's field converts.
    public static ImmutableArray<CilBodyElement> ToNative(CliTypeIdentity type, NativeMarshallingMembers members) =>
        OnStack([Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Op(CilOperation.ConvertNativeInt)], Of(members.DelegateToPointer, type));

    public static ImmutableArray<CilBodyElement> ToManaged(CliTypeIdentity type, NativeMarshallingMembers members) =>
        OnStack([Op(CilOperation.LoadNull)], Of(members.PointerToDelegate, type));

    private static ImmutableArray<CilBodyElement> OnStack(ImmutableArray<CilBodyElement> nothing, MethodInstanceModel conversion)
    {
        var some = new CilBodyLabel();
        var done = new CilBodyLabel();
        return
        [
            Op(CilOperation.Duplicate), Branch(CilOperation.BranchIfTrue, some),
            Op(CilOperation.Pop), .. nothing, Branch(CilOperation.Branch, done),
            Mark(some), Call(conversion),
            Mark(done),
        ];
    }

    private static MethodInstanceModel Of(MethodInstanceModel method, CliTypeIdentity type) => method with
    {
        MethodArguments = [type],
        Signature = method.Signature.Substitute([], [type]),
    };
}
