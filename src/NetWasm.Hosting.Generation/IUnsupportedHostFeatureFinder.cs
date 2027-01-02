// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public interface IUnsupportedHostFeatureFinder
{
    /// <summary>
    /// The first thing the program uses that a generated host does not serve, as a build log names it, or null when a
    /// generated host serves the whole program.
    /// </summary>
    string? Find(JavaScriptHostRequest request);
}
