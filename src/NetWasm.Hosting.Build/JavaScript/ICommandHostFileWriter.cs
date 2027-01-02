// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The finished bundle of a command's host, and what its module and declarations are written from and to.</summary>
internal sealed record CommandHostRequest(
    string BundlePath, string OutputPath, string DeclarationPath, ImmutableArray<PageHostFile> Files, bool FileMounts);

internal interface ICommandHostFileWriter
{
    /// <summary>Writes the module whose <c>run()</c> runs the program, and its declarations.</summary>
    void Write(CommandHostRequest request);
}
