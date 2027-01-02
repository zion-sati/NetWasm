// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILastMemoryWriter
{
    // Leaves how much memory this process needs, which the note names.
    void Write(string notePath);
}
