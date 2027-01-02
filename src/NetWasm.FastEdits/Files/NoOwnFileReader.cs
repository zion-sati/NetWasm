// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Files;

/// <summary>Takes every file for somebody else's.</summary>
internal sealed class NoOwnFileReader : IOwnFileReader
{
    public OwnFile? Read(string path, int longest) => null;
}
