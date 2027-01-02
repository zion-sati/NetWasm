// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IBarebonesEntryPointValidator
{
    // Refuses a program whose module nothing could call, or whose options name another kind of entry point.
    void Validate(MetadataCompilationSnapshot metadata, CompilerOptions options);
}
