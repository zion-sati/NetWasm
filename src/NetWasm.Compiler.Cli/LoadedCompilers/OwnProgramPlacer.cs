// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>Starts nwc from where it is: outside of Windows the file of a program that runs can be deleted and replaced.</summary>
internal sealed class OwnProgramPlacer : IProgramPlacer
{
    public PlacedProgram? Place(CompilerProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return new(program, null);
    }
}
