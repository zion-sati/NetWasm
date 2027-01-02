// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

// What the last compile left may not be readable for the program as it is edited. The program starts again then.
internal sealed class DecliningRunningProgramReader(IRunningProgramReader inner) : IRunningProgramReader
{
    private readonly IRunningProgramReader _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public CutoffFinding<RunningProgram> Read(EarlyCutoffRequest request)
    {
        try
        {
            return _inner.Read(request);
        }
        catch (RemovedDefinitionException removed)
        {
            return CutoffFinding<RunningProgram>.Blocked(removed.Message);
        }
        catch (UnitReplayMissException miss)
        {
            return CutoffFinding<RunningProgram>.Blocked($"the last compile does not answer: {miss.Message}");
        }
        catch (InvalidDataException damaged)
        {
            return CutoffFinding<RunningProgram>.Blocked($"the kept compile is damaged: {damaged.Message}");
        }
    }
}
