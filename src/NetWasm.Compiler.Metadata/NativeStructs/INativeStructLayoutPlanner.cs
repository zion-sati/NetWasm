// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Plans a struct's native layout for a stub, or null when runtime marshalling cannot pass it through one: a field of a
// reference type, a [MarshalAs] beyond a native type, auto layout, an inline array, or a type not readable here.
internal interface INativeStructLayoutPlanner
{
    NativeStructLayout? Plan(CliTypeIdentity type, int pointerSize);
}
