// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

public sealed record JavaScriptBundleRequest(
    string NodePath,
    string CommandPath,
    string EntryPath,
    string OutputPath,
    string Platform,
    bool Minify);

public interface IJavaScriptBundler
{
    void Bundle(JavaScriptBundleRequest request);
}
