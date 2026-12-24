// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.NativeStructs;

internal static class NativeStructurePlannerFactory
{
    public static INativeStructurePlanner Create(INativeStructSource structs, IMetadataIdentityBaseTypeResolver baseTypes) =>
        new NativeStructurePlanner(NativeStructTypePlannerFactory.Create(structs, baseTypes));
}
