// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// One kind of argument a marshalling stub passes. NativeMarshallingClassifier asks each kind in turn.
internal interface INativeArgumentPlanner
{
    // The argument's streams, or null for an argument of another kind. One of this kind NetWasm does not marshal fails the build.
    NativeArgumentStreams? Plan(NativeArgumentRequest request);
}
