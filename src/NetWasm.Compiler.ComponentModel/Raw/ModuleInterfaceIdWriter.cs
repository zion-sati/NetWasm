// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text;
using NetWasm.Compiler.ComponentModel.Debugging;

namespace NetWasm.Compiler.ComponentModel.Raw;

public sealed class ModuleInterfaceIdWriter : IModuleInterfaceIdWriter
{
    public byte[] Write(byte[] coreModule, string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return WasmCustomSections.Replace(
            coreModule,
            name => name == ModuleHostInterface.SectionName,
            [new(ModuleHostInterface.SectionName, Encoding.UTF8.GetBytes(id))]);
    }
}
