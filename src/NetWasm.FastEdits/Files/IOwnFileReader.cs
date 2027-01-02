// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Files;

internal interface IOwnFileReader
{
    // Null if it is not there, is longer, or if anyone but this user could have written it.
    OwnFile? Read(string path, int longest);
}
