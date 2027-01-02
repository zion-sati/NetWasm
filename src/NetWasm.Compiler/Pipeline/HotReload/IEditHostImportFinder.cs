// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IEditHostImportFinder
{
    // CoreLib's imports of what the world has that an ordinary edit may be the first to use. A host that takes output with
    // one call has that instead of the streams.
    ImmutableArray<EntityKey> Find(MetadataCompilationSnapshot metadata, ComponentBoundaryContract world, bool hostTakesOutput);
}
