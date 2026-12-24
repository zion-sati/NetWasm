// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

// One kind of result a marshalling stub returns. NativeMarshallingClassifier asks each kind in turn.
internal interface INativeResultPlanner
{
    // The result's streams, or null for a result of another kind. One of this kind NetWasm does not marshal fails the build.
    NativeResultStreams? Plan(NativeResultRequest request);
}
