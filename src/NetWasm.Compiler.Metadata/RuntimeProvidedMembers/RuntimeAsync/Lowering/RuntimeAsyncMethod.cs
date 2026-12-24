// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncAwaits;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// What one method's lowering works from. Method: the method whose body is built. Lowered: the runtime-async method,
// which is Method itself or the method whose separate body Method is. Resumes: what a frame's delegate calls, the
// lowered method or its resumption stub. Result is a stack type.
internal sealed record RuntimeAsyncMethod(
    MethodInstanceModel Method,
    MethodInstanceModel Lowered,
    MethodInstanceModel Resumes,
    CliTypeIdentity ReturnType,
    ResultShape Shape,
    CliTypeIdentity? Result,
    ImmutableArray<CliTypeIdentity> Parameters);
