// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

// Where an asynchronous export's wrapper keeps everything: the Wasm local each parameter starts at, then the wrapper's own
// locals from the task's on. The last ones exist only when the export needs them, so Locals lists what is declared.
internal sealed record AsyncExportFrame(
    ImmutableArray<int> ParameterLocals,
    int TaskLocal,
    ImmutableSortedDictionary<int, AsyncExportReference> References,
    JavaScriptValueFrame? Converted,
    ImmutableArray<CliValueKind> ResultFieldKinds,
    ImmutableArray<CliValueKind> Locals)
{
    public int HandleLocal => TaskLocal + 1;
    public int RootFrameLocal => TaskLocal + 2;
    public int ValueFrameLocal => TaskLocal + 3;
    public int FinalizerExceptionLocal => TaskLocal + 4;
    public int ExceptionFrameLocal => TaskLocal + 5;

    // Declared when a parameter is a reference.
    public int ArgumentFrameLocal => TaskLocal + 6;
    public int TemporaryI4 => TaskLocal + 7;
    public int ObjectTemporary => TaskLocal + 8;
    public int ArgumentLocal => TaskLocal + 9;

    // Declared when a parameter is converted: after the locals above.
    public int ConvertedFrameLocal => References.IsEmpty ? ArgumentFrameLocal : ArgumentLocal + 1;

    // The locals a value task's returned fields wait in come last.
    public int FirstResultFieldLocal => TaskLocal + Locals.Length - ResultFieldKinds.Length;
}

// A parameter that arrives as a host handle, and the slot of the argument root frame its managed object is kept in.
internal sealed record AsyncExportReference(CliTypeIdentity Type, int Slot);
