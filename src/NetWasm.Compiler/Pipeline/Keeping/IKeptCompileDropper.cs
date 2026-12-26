// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.Keeping;

internal interface IKeptCompileDropper
{
    // Removes the compile kept for the directory, which this one's inputs no longer describe, and says why the next build
    // compiles in full.
    void Drop(string directory, string reason);
}
