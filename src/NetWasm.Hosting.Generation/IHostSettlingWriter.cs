// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public interface IHostSettlingWriter
{
    /// <summary>
    /// Writes the function that gives a promise's value of an interop type to a managed task, or null for a type it does
    /// not give.
    /// </summary>
    HostExpression? Write(string type);
}
