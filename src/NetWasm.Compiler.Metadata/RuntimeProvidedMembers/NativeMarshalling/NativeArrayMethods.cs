// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// StubHelpers' methods for one element form: the native copy's memory for an array, its elements converted into it and back,
// and the copy freed with what its elements own.
internal sealed record NativeArrayMethods(
    MethodInstanceModel Space,
    MethodInstanceModel ToNative,
    MethodInstanceModel ToManaged,
    MethodInstanceModel Free,
    // Frees what the elements point to, not the array; null when they point to nothing.
    MethodInstanceModel? FreeContents);
