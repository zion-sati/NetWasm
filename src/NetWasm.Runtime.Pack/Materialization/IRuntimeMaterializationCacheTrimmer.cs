// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Runtime.Pack.Materialization;

internal interface IRuntimeMaterializationCacheTrimmer
{
    // Removes the shared cache's least recently used entries once they pass its capacity.
    void Trim(string sharedDirectory);
}
