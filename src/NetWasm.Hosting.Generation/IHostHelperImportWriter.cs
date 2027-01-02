// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public interface IHostHelperImportWriter
{
    /// <summary>Writes the import statements for helpers, each named once.</summary>
    string Write(IEnumerable<HostHelper> helpers);
}
