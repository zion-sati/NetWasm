// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IJavaScriptRuntimeManifestReader
{
    /// <summary>
    /// The runtime modules a generated entry imports, by name, from the <c>runtime.json</c> the runtime bundler writes
    /// beside its files.
    /// </summary>
    ImmutableDictionary<string, JavaScriptRuntimeModule> Read(string path);
}
