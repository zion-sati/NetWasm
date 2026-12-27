// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface ICommandLineDescriber
{
    // What tells this compile from another one of the project.
    IEnumerable<string> Describe(NwcArguments arguments);
}
