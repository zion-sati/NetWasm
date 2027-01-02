// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Another compile's answers may have other numbers than the module that was kept, so none of them stand for it.
internal sealed class KeptUnitStoreOpener(IUnitStoreLoader stores) : IKeptUnitStoreOpener
{
    private readonly IUnitStoreLoader _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public UnitStore Open(string directory, Guid compile)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        var store = _stores.Load(directory);
        if (store.Compile == compile) return store;
        store.Dispose();
        return UnitStore.Empty;
    }
}
