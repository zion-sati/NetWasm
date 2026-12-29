// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Runtime.Pack.Materialization;

internal interface IRuntimeMaterializationCacheUseMarker
{
    // Records that an entry of the shared cache was used, so trimming removes it later than the ones that were not.
    void Mark(string entryDirectory);
}
