// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Environments;

internal interface IEnvironmentNoter
{
    /// <summary>Notes the variables of this process that change what nwc does.</summary>
    EnvironmentNote Note();
}
