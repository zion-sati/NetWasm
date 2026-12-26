// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.ComponentModel.NativeLibraries;

// The stack comes first and grows down to address 0, as in a program without libraries, so a stack that runs out traps.
public sealed class NativeLibraryLinkArgumentBuilder : INativeLibraryLinkArgumentBuilder
{
    public ImmutableArray<string> Build(NativeLibraryLinkRequest request, string allowedUndefinedPath, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(allowedUndefinedPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        var dataStart = BarebonesMemory.FrameSize(Math.Max(request.StaticDataEnd, BarebonesMemory.StackSize));
        return
        [
            request.Target == WasmTarget.Wasm64 ? "-mwasm64" : "-mwasm32",
            "-Bstatic",
            "--strip-all",
            "--no-entry",
            "--gc-sections",
            "--stack-first",
            "-z", FormattableString.Invariant($"stack-size={BarebonesMemory.StackSize}"),
            FormattableString.Invariant($"--global-base={dataStart}"),
            FormattableString.Invariant($"--table-base={request.FunctionTableSize}"),
            "--export-memory",
            "--export-table",
            .. request.Functions.Prepend(NativeLibraryExports.Constructors).Prepend(NativeLibraryExports.StackPointer)
                .Select(static name => $"--export={name}"),
            $"--allow-undefined-file={allowedUndefinedPath}",
            .. request.Archives,
            "-o", outputPath,
        ];
    }
}
