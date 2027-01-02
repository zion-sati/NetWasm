// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.NativeLibraries;

public interface INativeLibraryLinkArgumentBuilder
{
    // The arguments wasm-ld links the libraries with. The file at allowedUndefinedPath names the functions the program defines.
    ImmutableArray<string> Build(NativeLibraryLinkRequest request, string allowedUndefinedPath, string outputPath);
}
