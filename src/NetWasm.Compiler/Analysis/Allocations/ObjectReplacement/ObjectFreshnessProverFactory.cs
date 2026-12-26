// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal static class ObjectFreshnessProverFactory
{
    public static ObjectFreshnessProver Create()
    {
        var locals = new LocalOriginFinder();
        return new(new ObjectStoreReader(), locals, new BlockOriginFinder(locals, new RegionOriginFinder(locals)), new OriginAgreementVerifier());
    }
}
