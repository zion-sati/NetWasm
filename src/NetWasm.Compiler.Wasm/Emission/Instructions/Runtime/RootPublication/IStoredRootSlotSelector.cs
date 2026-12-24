// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface IStoredRootSlotSelector
{
    // The slots a publication writes: not one whose value the proofs say is unchanged or already zero, nor an
    // authoritative root's.
    StoredRootSlots Select(RootPublicationSite site);
}
