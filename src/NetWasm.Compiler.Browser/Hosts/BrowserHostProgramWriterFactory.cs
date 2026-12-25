// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Browser.Hosts;

internal static class BrowserHostProgramWriterFactory
{
    public static IBrowserHostProgramWriter Create() => new BrowserHostProgramWriter(
        new WasmFunctionImportReader(), new ModuleInterfaceIdWriter(), HostProgramGeneratorFactory.Create(), new BrowserHostEntryWriter());
}
