// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.NativeLibraries;

public interface INativeLibraryLinker
{
    // The program with what it uses of its native libraries, in one module: they share its memory, stack and function table,
    // and call the functions it exports by name.
    byte[] Link(byte[] program, NativeLibraryLinkRequest request);
}
