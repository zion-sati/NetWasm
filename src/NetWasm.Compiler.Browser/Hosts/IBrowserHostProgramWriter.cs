// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Browser.Hosts;

internal interface IBrowserHostProgramWriter
{
    /// <summary>Writes the host of a linked module, and the module with the id that ties the two.</summary>
    BrowserHostProgram Write(BrowserHostProgramRequest request);
}
