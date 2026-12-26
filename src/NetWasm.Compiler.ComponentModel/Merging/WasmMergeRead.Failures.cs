// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Merging;

// How the reader reports a module it cannot read: a compiler diagnostic here. The runtime pack compiles the reader's
// other files into its build task and reports in its own way (LinkedModuleReadFailures.cs).
internal static partial class WasmMergeRead
{
    public static Core.CompilerException TypedReferences() =>
        Invalid("a core module uses typed references, which the merger does not renumber");

    public static Core.CompilerException Unsupported(string instruction) =>
        Invalid($"a core module uses instruction {instruction}, which the merger does not copy");

    public static Core.CompilerException Invalid(string message) => ComponentException.Invalid(message);
}
