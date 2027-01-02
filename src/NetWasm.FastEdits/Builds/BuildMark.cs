// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Builds;

/// <summary>
/// The empty file that a build leaves in the folder of the edits when it starts, in place of the one of the build before. While it is
/// there no other build has started.
/// </summary>
internal static class BuildMark
{
    public const string Extension = ".build";

    public static string Name(string identity) => identity + Extension;
}
