// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface ICustomHostFileWriter
{
    /// <summary>Writes the module that has <c>createHost()</c>, and its TypeScript types.</summary>
    void Write(CustomHostRequest request);
}
