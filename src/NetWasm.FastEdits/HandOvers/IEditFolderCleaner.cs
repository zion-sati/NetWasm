// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.HandOvers;

internal interface IEditFolderCleaner
{
    // Deletes the folders of all edits but this one.
    void Clean(string folder, string? but);
}
