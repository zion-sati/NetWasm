// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public sealed class Wasm32HostAddressWriter : IHostAddressWriter
{
    // An address of 2 GiB or more arrives as a negative i32.
    public string Write(string value) => $"{value} >>> 0";
}
