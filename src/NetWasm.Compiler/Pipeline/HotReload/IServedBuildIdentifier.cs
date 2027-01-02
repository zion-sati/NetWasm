// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IServedBuildIdentifier
{
    // The ID of the build an edit makes of another (HotReloadBuild.Id): the other's own where the edit changes nothing in its module.
    string Identify(string from, EditedMethodPatch patch, BuildIdChange? symbols);
}
