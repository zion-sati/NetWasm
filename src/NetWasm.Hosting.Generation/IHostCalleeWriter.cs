// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public interface IHostCalleeWriter
{
    /// <summary>
    /// Writes the expression that finds the JavaScript function a [JSImport] calls, when the host starts, or null for a
    /// function a generated host does not have.
    /// </summary>
    HostExpression? Write(HostInteropImport import);
}
