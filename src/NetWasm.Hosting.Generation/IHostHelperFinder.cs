// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public interface IHostHelperFinder
{
    /// <summary>The helper for an interop type, or null for a type it has none for.</summary>
    HostHelper? Find(string type);
}
