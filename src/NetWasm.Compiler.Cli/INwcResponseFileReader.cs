// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli;

internal interface INwcResponseFileReader
{
    // The arguments a response file holds. Its faults are errors in line order: a line that names another response
    // file, or that leaves a quote open.
    NwcResponseFile Read(string path);
}
