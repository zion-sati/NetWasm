// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public interface IWitCatalogWorldItemValidator
{
    // Rejects a world whose import or export is missing, is both an interface and a function or neither, or names an
    // interface the document does not define.
    void Validate(WitDocument document, WitWorld world);
}
