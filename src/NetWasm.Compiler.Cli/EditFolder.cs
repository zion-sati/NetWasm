// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli;

/// <summary>The folder of an edit that no build has made: one of the project's, by a name nobody can guess.</summary>
internal sealed record EditFolder(string Folder, string Name)
{
    public const int NameLength = 32;
}
