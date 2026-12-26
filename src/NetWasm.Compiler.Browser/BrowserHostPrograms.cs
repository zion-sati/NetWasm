// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Browser.Hosts;

namespace NetWasm.Compiler.Browser;

/// <summary>Writes the JavaScript host of a linked raw module, the same one the SDK's build writes.</summary>
public static class BrowserHostPrograms
{
    private static readonly IBrowserHostProgramWriter Writer = BrowserHostProgramWriterFactory.Create();

    /// <exception cref="Core.CompilerException">The program uses something no JavaScript host serves; the message names it.</exception>
    public static BrowserHostProgram Write(BrowserHostProgramRequest request) => Writer.Write(request);
}
