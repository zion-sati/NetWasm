// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Writes the function that serves one WASI import.</summary>
public interface IHostWasiFunctionWriter
{
    /// <summary>The function for one of the program's imports, or null when a generated host does not serve it.</summary>
    HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import);
}
