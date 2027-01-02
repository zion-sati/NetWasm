// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel;

public interface IAvailableMemoryReader
{
    // The memory, in bytes, new work can use before the machine or its container is full; null when unknown.
    long? Read();
}
