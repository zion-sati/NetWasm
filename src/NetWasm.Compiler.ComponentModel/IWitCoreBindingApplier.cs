// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel;

public interface IWitCoreBindingApplier
{
    // The document with the core module name of each of the world's interfaces, which the inventory (the text of a module
    // that wasm-tools writes for the world) must hold with exactly the interface's members.
    WitDocument Apply(WitDocument document, WitWorld world, string coreBindingInventory);
}
