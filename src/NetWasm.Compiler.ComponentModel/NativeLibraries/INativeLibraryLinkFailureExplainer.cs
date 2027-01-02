// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.NativeLibraries;

public interface INativeLibraryLinkFailureExplainer
{
    // The compiler's error for a failed wasm-ld run.
    CompilerException Explain(ToolResult result);
}
