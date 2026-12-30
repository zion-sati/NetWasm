// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Edits;

/// <summary>Some file was saved. Which one is not said: the disk is looked at anyway.</summary>
/// <param name="HasOtherFiles">A C# file is there that no build knew.</param>
internal readonly record struct FileSaved(bool HasOtherFiles);
