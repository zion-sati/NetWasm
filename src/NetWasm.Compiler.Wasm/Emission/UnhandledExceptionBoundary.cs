// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission;

// Code that no exception leaves, and where it keeps what its boundary needs: LocalKinds from FirstLocal on.
internal sealed record UnhandledExceptionBoundary(
    RuntimeImportSelection RuntimeImports,
    int FirstLocal,
    CliValueKind ResultType,
    int ResultLocal,
    // The program's own code may be waiting for this code to return. The host is told that the program ended, because
    // the failure of the call that JavaScript made does not say so.
    bool WithinProgram = false,
    // Called with the exception before it is reported.
    int? ExceptionObserver = null)
{
    // The exception, the root frame, the type id, the message and its length, the stack trace and its length.
    public static ImmutableArray<CliValueKind> LocalKinds { get; } =
    [
        CliValueKind.ManagedReference,
        CliValueKind.ManagedAddress,
        CliValueKind.I4,
        CliValueKind.ManagedReference,
        CliValueKind.I4,
        CliValueKind.ManagedReference,
        CliValueKind.I4,
    ];
}
