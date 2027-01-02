// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public interface IHostValueLowerer
{
    /// <summary>
    /// Writes the Wasm value of a JavaScript value of an interop type, which fails at run time for a value the type does
    /// not take, or null for a type it does not lower.
    /// </summary>
    HostExpression? Lower(string type, string value);
}
