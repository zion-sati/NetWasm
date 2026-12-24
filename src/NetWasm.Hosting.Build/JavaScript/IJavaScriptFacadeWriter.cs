// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IJavaScriptFacadeWriter
{
    /// <summary>
    /// Writes the runtime's facade modules over the hosting sources, replacing any other module in the directory. Their
    /// set never depends on the project: the bundler splits shared code by which facades use it, so a different set
    /// would change every file.
    /// </summary>
    void Write(string directory, string hostingRoot);
}
