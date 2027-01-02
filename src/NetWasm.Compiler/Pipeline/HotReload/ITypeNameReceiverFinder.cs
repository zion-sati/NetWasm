// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ITypeNameReceiverFinder
{
    // The core library's method that gives a running program the names of types it did not start with.
    EntityKey Find(MetadataCompilationSnapshot metadata);
}
