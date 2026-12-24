// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Debugging;

public interface IWasmDebugLineScanner
{
    // Finds the source lines of a linked Debug module. With managed stack traces on, the compiler emits
    // `i32.const <method ID>; i32.const <symbol ID>; call <stack trace frame location>` before each CIL instruction; the
    // symbol ID names a source line of the method, or is the method's own ID at a hidden sequence point. The callee is
    // the function most markers call, so the scan needs no names. A row starts at each marker's call (a constant may emit
    // no machine code of its own), and a line-0 row starts after each block end and each unconditional transfer, so code
    // the compiler generates at a join (a rethrow, a spill) does not take the line of the statement before it.
    // The first pass reads every body for its markers; only the bodies with source lines are read again for their joins.
    // A document named by a URL (a library's Source Link, as CoreLib's frames are) is no file a debugger can open, and
    // DWARF would read it as a path under the compilation directory: its code keeps its name but has no lines.
    WasmDebugLines Scan(byte[] coreModule, string?[] symbols);
}
