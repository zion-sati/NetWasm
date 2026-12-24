// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel;

public interface IWitCoreBindingInventoryReader
{
    // The core names a module's text imports and exports for its world's interfaces. A resource the world exports has
    // its functions among the imports, under the interface's name; they count with its exports.
    WitCoreBindingInventory Read(string wat);
}
