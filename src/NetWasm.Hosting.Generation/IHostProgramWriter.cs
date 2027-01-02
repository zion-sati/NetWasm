// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public interface IHostProgramWriter
{
    /// <summary>Writes the JavaScript module with a program's own import, WASI and export lines.</summary>
    string Write(JavaScriptHostRequest request);
}
