// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

namespace NetWasm.Compiler.ComponentModel.Merging;

// The compiler's module reader, compiled into this task (NetWasm.Runtime.Pack.csproj), reports as the pack does.
internal static partial class WasmMergeRead
{
    public static InvalidOperationException TypedReferences() => Invalid("a core module uses typed references");

    public static InvalidOperationException Unsupported(string instruction) =>
        Invalid($"it uses instruction {instruction}, which the linker's output does not");

    public static InvalidOperationException Invalid(string message) =>
        new($"The linked runtime module is invalid: {message}.");
}
