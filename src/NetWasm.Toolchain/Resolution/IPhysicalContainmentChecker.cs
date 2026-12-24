// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Toolchain.Resolution;

internal interface IPhysicalContainmentChecker
{
    // Rejects a candidate that lies outside the root once every link in both paths is followed.
    void Check(string root, string candidate);
}
