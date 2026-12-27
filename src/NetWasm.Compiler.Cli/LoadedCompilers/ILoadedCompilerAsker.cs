// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface ILoadedCompilerAsker
{
    // What the project's loaded compiler makes of this command line, or null if none runs or it does not answer.
    LoadedCompilerAnswer? Ask(NwcArguments arguments, string notePath);
}
