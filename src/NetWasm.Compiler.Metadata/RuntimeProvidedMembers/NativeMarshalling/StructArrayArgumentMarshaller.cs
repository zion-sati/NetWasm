// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// An array of structs that convert (NativeStructLayout) passed by value, as desktop .NET passes it: a zeroed native copy
// of every element, null for a null array, that the array fills when it goes in and that comes back into the array only
// with [Out]. The stub's finally frees the copy and the strings its elements point to.
internal static class StructArrayArgumentMarshaller
{
    public static NativeArgumentStreams Plan(int argument, CliTypeIdentity element, INativeStructCopier copier, bool isIn,
        bool isOut, NativeMarshallingMembers members)
    {
        var native = new CilBodyLocal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
        var walk = new NativeStructArrayWalk(element, [Argument(argument)], native);
        return new(
            Locals: isIn || isOut ? [native, .. walk.Locals] : [native],
            Marshal:
            [
                Argument(argument), .. copier.LoadSize, Op(CilOperation.ConvertNativeUInt), Call(members.StructArraySpace),
                Store(native), .. isIn ? NativeStructArrayLoop.Copy(walk, copier, NativeCopyDirection.ToNative) : [],
            ],
            Load: [Load(native)],
            Unmarshal:
            [
                // The array holds its structs' delegates.
                .. isIn && !copier.Delegates.KeepAlive([]).IsEmpty ? [Argument(argument), Call(members.KeepAlive)] : ImmutableArray<CilBodyElement>.Empty,
                .. isOut ? NativeStructArrayLoop.Copy(walk, copier, NativeCopyDirection.ToManaged) : [],
            ],
            Cleanup: [.. isIn || isOut ? NativeStructArrayLoop.FreeStrings(walk, copier) : [], Load(native), Call(members.FreeNative)]);
    }
}
