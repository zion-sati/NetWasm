// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Interop;

internal interface IAsyncComponentExportResolver
{
    // The core exports of a world's asynchronous functions, by name.
    ImmutableArray<AsyncComponentExport> Resolve(MetadataCompilationSnapshot metadata, WitDocument document, WitWorld world);
}
