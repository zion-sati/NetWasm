// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.Digests;

internal interface IFileDigestKeeper
{
    // Notes the digests this build read, for the next one.
    void Keep();
}
