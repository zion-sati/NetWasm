// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

public static class ModuleDataAppenderFactory
{
    public static IModuleDataAppender Create() => new ModuleDataAppender(new AppendedDataWriter(new StaticDataWriter()));
}
