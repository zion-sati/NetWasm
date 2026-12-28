// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILastMemoryReader
{
    // What the last process of this note held, or null if that is not known.
    LastMemory? Read(string notePath);
}
