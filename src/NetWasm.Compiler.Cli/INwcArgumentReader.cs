// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Cli;

internal interface INwcArgumentReader
{
    // The options and inputs a command line holds, and what could not be read of it. knownOptions names the command's
    // own options, besides the common ones.
    NwcArguments Read(IReadOnlyList<string> arguments, IReadOnlySet<string> knownOptions);
}
