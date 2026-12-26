// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public sealed class Wasm64HostAddressWriter : IHostAddressWriter
{
    // An i64 arrives as a BigInt. Every address of a memory an engine can make is an exact number.
    public string Write(string value) => $"Number({value})";
}
