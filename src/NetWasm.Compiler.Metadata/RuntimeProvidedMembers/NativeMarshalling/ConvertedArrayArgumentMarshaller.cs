// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// An array of bool, ANSI char or string elements passed by value, as desktop .NET's ILNativeArrayMarshaler passes it: a
// native copy, null for a null array, that the array fills when it goes in and that comes back into the array only with
// [Out]. The stub's finally frees the copy and the strings its elements then name.
internal static class ConvertedArrayArgumentMarshaller
{
    public static NativeArgumentStreams Plan(int argument, NativeArrayMethods methods, bool isIn, bool isOut)
    {
        var native = new CilBodyLocal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
        return new(
            Locals: [native],
            Marshal:
            [
                Argument(argument), Call(methods.Space), Store(native),
                .. isIn ? Convert(argument, native, methods.ToNative) : [],
            ],
            Load: [Load(native)],
            Unmarshal: isOut ? Convert(argument, native, methods.ToManaged) : [],
            Cleanup: Unless(native, [Load(native), .. Length(argument), Call(methods.Free)]));
    }

    private static ImmutableArray<CilBodyElement> Convert(int argument, CilBodyLocal native, MethodInstanceModel method) =>
        Unless(native, [Argument(argument), Load(native), .. Length(argument), Call(method)]);

    // The native copy is null exactly when the array is.
    private static ImmutableArray<CilBodyElement> Unless(CilBodyLocal isNull, ImmutableArray<CilBodyElement> elements)
    {
        var done = new CilBodyLabel();
        return [Load(isNull), Branch(CilOperation.BranchIfFalse, done), .. elements, Mark(done)];
    }

    private static ImmutableArray<CilBodyElement> Length(int argument) =>
        [Argument(argument), Op(CilOperation.LoadArrayLength), Op(CilOperation.ConvertInt32)];
}
