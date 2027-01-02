// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public interface IHostTableWriter
{
    /// <summary>Writes the function that makes one table of a program's functions, and the helpers its lines call.</summary>
    HostExpression Write(JavaScriptHostRequest request);
}
