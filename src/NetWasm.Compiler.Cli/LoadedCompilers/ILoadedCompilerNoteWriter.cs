// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface ILoadedCompilerNoteWriter
{
    // A loaded compiler that no file names ends by itself.
    void Write(string path, LoadedCompilerNote note);
}
