// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IAddedFieldStorageFinder
{
    // The core library's methods that find and keep the value of a field that an edit adds to a class.
    ImmutableArray<EntityKey> Find(MetadataCompilationSnapshot metadata);
}
