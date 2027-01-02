// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public interface IHostImportWriter
{
    /// <summary>
    /// Writes the function the program imports for a [JSImport], which calls a JavaScript function, or null for an
    /// import of another kind.
    /// </summary>
    HostExpression? Write(HostInteropImport import, string callee);
}
