// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IProjectTaker
{
    // Takes the project over from its loaded compiler, which did not compile it. Nobody else who knew of that one compiles until this
    // is disposed. Asked is null for a build that ended it before. Throws CompilerException if another one took it over, or may have.
    IDisposable Take(LoadedCompilerNote? asked, bool tookRequest, string notePath);
}
