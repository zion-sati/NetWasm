// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

// Writes the body alone and keeps the boundary it was given.
internal sealed class RecordingUnhandledExceptionBoundary : IUnhandledExceptionBoundaryEmitter
{
    public UnhandledExceptionBoundary? Boundary { get; private set; }

    public void Emit(IWasmInstructionWriter code, UnhandledExceptionBoundary boundary, Action emitBody)
    {
        Boundary = boundary;
        emitBody();
    }
}
