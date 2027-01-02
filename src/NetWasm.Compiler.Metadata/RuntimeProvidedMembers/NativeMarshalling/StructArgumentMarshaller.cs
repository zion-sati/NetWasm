// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// A struct that converts (NativeStructLayout), passed as desktop .NET passes it: its native copy, filled from the
// caller's value before the call. By value the function takes the copy as the Wasm C ABI passes a struct, its single
// scalar or its address, and the caller's value never changes, as desktop .NET's by-value pass is in only. By
// reference the function takes the copy's address; in, the caller's value fills it, and out, it copies back into the
// caller's variable after the call. An out-only copy starts zeroed, so the function reads no value. The strings the copy points to after
// the call are freed, as desktop .NET frees them; a function that takes the struct by value may move its pointers in the memory
// it gets, so it gets a second copy, and the first keeps the strings.
internal static class StructArgumentMarshaller
{
    public static NativeArgumentStreams Plan(int argument, INativeStructCopier copier, CliTypeIdentity native,
        bool byReference, bool isIn, bool isOut)
    {
        var buffer = new CilBodyLocal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
        ImmutableArray<CilBodyElement> managed = byReference
            ? [Argument(argument)]
            : [Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(argument))];
        var free = copier.Strings.Free(buffer);
        var passed = !byReference && !free.IsEmpty && native.CanonicalName == "primitive:nativeint" ? new CilBodyLocal(native) : buffer;
        ImmutableArray<CilBodyElement> load = native.CanonicalName == "primitive:nativeint"
            ? [Load(passed)]
            : [Load(buffer), Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(native))];
        return new(
            Locals: passed == buffer ? [buffer] : [buffer, passed],
            Marshal:
            [
                .. NativeStructBuffer.Allocate(buffer, copier.NativeSize, zero: !isIn || !free.IsEmpty),
                .. isIn ? copier.Copy(managed, buffer, NativeCopyDirection.ToNative) : [],
                .. passed == buffer ? ImmutableArray<CilBodyElement>.Empty : NativeStructBuffer.Duplicate(buffer, passed, copier.NativeSize),
            ],
            Load: load,
            Unmarshal: [.. isIn ? copier.Delegates.KeepAlive(managed) : [], .. byReference && isOut ? copier.Copy(managed, buffer, NativeCopyDirection.ToManaged) : []],
            Cleanup: free.IsEmpty ? [] : WhenAllocated(buffer, free));
    }

    // An argument before it may have failed to convert.
    private static ImmutableArray<CilBodyElement> WhenAllocated(CilBodyLocal buffer, ImmutableArray<CilBodyElement> elements)
    {
        var done = new CilBodyLabel();
        return [Load(buffer), Branch(CilOperation.BranchIfFalse, done), .. elements, Mark(done)];
    }
}
