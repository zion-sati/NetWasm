// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IKeptDefinitionSelector
{
    // How a compile that may be served from the last one knows its assemblies' definitions; null by their images.
    IDefinitionAssigner? Select(CompilerOptions options, LastCompilationInputs? last);
}
