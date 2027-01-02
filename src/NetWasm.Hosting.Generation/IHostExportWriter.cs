// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public interface IHostExportWriter
{
    /// <summary>
    /// Writes the function JavaScript calls for a [JSExport], or null for an export of another kind.
    /// </summary>
    HostExpression? Write(HostInteropExport exported);
}
