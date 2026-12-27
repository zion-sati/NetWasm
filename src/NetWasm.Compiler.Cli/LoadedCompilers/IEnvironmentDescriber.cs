// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IEnvironmentDescriber
{
    // The variables that nwc, .NET or wasm-tools read, with their values.
    IEnumerable<string> Describe(IReadOnlyDictionary<string, string> variables);
}
