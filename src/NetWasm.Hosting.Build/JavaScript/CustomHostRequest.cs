// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>What a published custom host is made of: its bundle, the app's exports, and the files the app may ask for.</summary>
internal sealed record CustomHostRequest(
    string BundlePath,
    string OutputPath,
    string DeclarationPath,
    ImmutableArray<WorkerJavaScriptExport> Exports,
    ImmutableArray<PageHostFile> Files)
{
    /// <summary>Whether the program uses files, which JavaScript may then mount.</summary>
    public bool FileMounts { get; init; }
}
