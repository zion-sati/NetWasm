// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.FastEdits.Files;

/// <summary>What tells that a file was written.</summary>
internal readonly record struct FileState(long Size, DateTime Written)
{
    /// <summary>That of no file, for one of which it is not known what a build read.</summary>
    public static readonly FileState Unknown = new(-1, default);

    /// <summary>That of what is not there and would count.</summary>
    public static readonly FileState Missing = new(-2, default);
}
