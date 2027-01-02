// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public interface IHostResultWriter
{
    /// <summary>
    /// Writes the statement that stores a JavaScript value of an interop type at a memory address, or null for a type
    /// it does not store.
    /// </summary>
    HostExpression? Write(string type, string address, string value);
}
