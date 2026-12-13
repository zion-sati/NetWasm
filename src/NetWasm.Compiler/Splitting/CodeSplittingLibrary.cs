// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Splitting;

// The core library's code-splitting API (NetWasm/Splitting/LazyModule.cs) by name, so the partition, the forwarder
// reader and the reachability rule that keeps the stand-ins' callee read the same members.
internal static class CodeSplittingLibrary
{
    internal const string Namespace = "NetWasm.Splitting";
    internal const string LazyModule = "LazyModule";
    internal const string LazyModuleHost = "LazyModuleHost";
    internal const string LoadAsync = "LoadAsync";

    // What the partition analysis puts in place of a piece's lambda.
    internal const string Unknown = "Unknown";

    // What a piece's stand-ins call while the piece is not loaded.
    internal const string NotLoaded = "NotLoaded";

    // Reached only by a build that splits and loads a piece from the host.
    internal const string LoadFromHost = "LoadFromHostAsync";
}
