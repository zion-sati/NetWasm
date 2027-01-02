// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli;

internal interface IRestartReporter
{
    // Tells who edits a running app why it starts again, if this build makes it.
    void Report(ManagedModuleCompilation compilation);
}
