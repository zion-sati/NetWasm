// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IProcessStarter
{
    // Starts this nwc once more, with the text as its whole input. Null if it did not start.
    RunningProcess? Start(string argument, string input);
}
