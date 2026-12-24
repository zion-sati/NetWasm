// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Worlds;

public interface IWitWorldSelector
{
    // The document's only world when none is requested, else the one a request names: by its own name, or by its
    // package's as `namespace:package/world@version`, the version optional, with WIT keywords escaped or not. No match,
    // or more than one, is an error.
    WitWorld SelectWorld(WitDocument document, string? requestedWorld);
}
