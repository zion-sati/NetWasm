// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>What a loaded compiler is told as it starts, through its standard input: the name of its pipe, the file that names it,
/// the development server's file, the nwc of the build, of which it may be a copy, and the arguments of the compile it serves.</summary>
internal sealed record LoadedCompilerStart(string Name, string NotePath, string ServerPath, CompilerProgram Program, ImmutableArray<string> Arguments);
