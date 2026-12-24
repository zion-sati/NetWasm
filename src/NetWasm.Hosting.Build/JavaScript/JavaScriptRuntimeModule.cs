// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// A runtime module's file, every file it loads when it loads, itself included, and the files it loads only when its
/// code first needs them, which a deployment publishes but a page does not preload.
/// </summary>
internal sealed record JavaScriptRuntimeModule(string File, ImmutableArray<string> Files, ImmutableArray<string> LazyFiles);
