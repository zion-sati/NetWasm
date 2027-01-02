// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata;

internal interface IMaterializationRenewer
{
    // What the snapshot's materialization is, made from that of an earlier compilation. None where so many assemblies changed since
    // that it is better made anew.
    MetadataCompilationMaterialization? Renew(MetadataCompilationMaterialization earlier, MetadataCompilationSnapshot snapshot);
}
