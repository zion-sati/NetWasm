// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IBaseModuleChangeCollector
{
    // What an edit changes with those since the base before it; the base is the module it edits where there were none. Null where
    // that is not the whole module there is, so that this build's module has to be the next base.
    BaseModuleChanges? Collect(string? wholeModule, BaseModuleChanges? earlier, PatchContent edit);
}
