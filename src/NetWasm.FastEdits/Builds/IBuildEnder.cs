// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Builds;

internal interface IBuildEnder
{
    /// <summary>Allows fast edits after this build, unless another one started since.</summary>
    void End(string folder, SessionNote note);
}
