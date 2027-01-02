// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Copies a struct between its managed value and its native copy (NativeStructLayout) in a marshalling stub's CIL.
internal interface INativeStructCopier
{
    // The bytes the native copy needs: the larger of the struct's wasm32 and wasm64 layouts (NativeStructBuffer).
    int NativeSize { get; }

    // Pushes the native copy's size on the target, as a native-sized integer: the distance between an array's elements.
    ImmutableArray<CilBodyElement> LoadSize { get; }

    // Copies the managed struct at the address the elements push into the native copy at the buffer's address, or the
    // native copy back into the managed struct.
    ImmutableArray<CilBodyElement> Copy(ImmutableArray<CilBodyElement> managed, CilBodyLocal buffer,
        NativeCopyDirection direction);

    // The delegates among the struct's fields, whose pointers the native copy holds.
    INativeStructDelegateKeeper Delegates { get; }

    // The strings among them, which the native copy owns.
    INativeStructStringFreer Strings { get; }
}
