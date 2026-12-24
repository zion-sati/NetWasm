// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public interface IHostValueLifter
{
    /// <summary>Writes the JavaScript value of a Wasm value of an interop type, or null for a type it does not lift.</summary>
    HostExpression? Lift(string type, string value);
}
