// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The locks in the folder of a project's edits. An edit holds the first and its nwc the second; a build waits for both.</summary>
internal static class EditLockNames
{
    public const string Edit = "edit.lock";
    public const string Nwc = "nwc.lock";
}
