// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// The kept program as the pipeline asks for it: where the last compile does not answer what the edited methods ask, or
/// what it kept is damaged, all methods are analyzed rather than the compile failing.
/// </summary>
internal sealed class DecliningKeptProgramAnalyzer(IKeptProgramAnalyzer inner) : IKeptProgramAnalyzer
{
    private readonly IKeptProgramAnalyzer _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public CutoffFinding<ReachableProgram> Analyze(EarlyCutoffRequest request)
    {
        try
        {
            return _inner.Analyze(request);
        }
        catch (UnitReplayMissException miss)
        {
            return CutoffFinding<ReachableProgram>.Blocked($"the last compile does not answer: {miss.Message}");
        }
        catch (InvalidDataException damaged)
        {
            return CutoffFinding<ReachableProgram>.Blocked($"the kept compile is damaged: {damaged.Message}");
        }
    }
}
