// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IHotReloadRequestValidator
{
    // Fails a hot-reload build the options cannot give.
    void Validate(MetadataCompilationSnapshot metadata, CompilerOptions options);
}
