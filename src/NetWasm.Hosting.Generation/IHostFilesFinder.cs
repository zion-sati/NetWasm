// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Finds the files a program works on, or null when it gets them another way.</summary>
public interface IHostFilesFinder
{
    HostWasiState? Find(JavaScriptHostRequest request);
}
