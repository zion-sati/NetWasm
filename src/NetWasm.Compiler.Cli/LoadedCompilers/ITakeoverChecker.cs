// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface ITakeoverChecker
{
    // Whether another build took the project from a loaded compiler that took a request and gave no answer.
    bool IsTakenOver(LoadedCompilerNote asked, string notePath);
}
