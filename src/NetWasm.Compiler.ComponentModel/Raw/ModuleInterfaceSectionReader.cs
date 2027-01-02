// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using NetWasm.Compiler.ComponentModel.Debugging;

namespace NetWasm.Compiler.ComponentModel.Raw;

public sealed class ModuleInterfaceSectionReader : IModuleInterfaceSectionReader
{
    public string? Read(byte[] coreModule) =>
        WasmCustomSections.Find(coreModule, ModuleHostInterface.SectionName) is { } id ? Encoding.UTF8.GetString(id) : null;
}
