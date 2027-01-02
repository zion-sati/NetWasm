// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IProgramPlacer
{
    /// <summary>
    /// The program to start so that its file may stay in use, or null where there is none. It is the one that was checked until
    /// the result is disposed.
    /// </summary>
    PlacedProgram? Place(CompilerProgram program);
}
