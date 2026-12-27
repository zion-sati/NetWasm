// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// A project's loaded compiler, as the file in the project's folder under obj names it: the name of its pipe, 32 lower-case
/// hexadecimal digits, and its process.
/// </summary>
internal sealed record LoadedCompilerNote(string Name, RunningProcess Process)
{
    public const int NameLength = 32;
}
