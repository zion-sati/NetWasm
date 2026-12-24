// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public interface IHostAddressWriter
{
    /// <summary>Writes a managed reference or pointer that arrives as a Wasm value as a JavaScript number.</summary>
    string Write(string value);
}
