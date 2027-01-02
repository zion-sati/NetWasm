// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IAheadReader
{
    // Reads what the project's next edit will need, where a compile was kept that was not read yet.
    void Read(NwcArguments arguments);
}
