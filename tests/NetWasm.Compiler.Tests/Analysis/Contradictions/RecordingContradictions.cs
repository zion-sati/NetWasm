// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Contradictions;

namespace NetWasm.Compiler.Tests.Analysis.Contradictions;

internal sealed class RecordingContradictions : IProgramContradictionRecorder
{
    public List<string> Found { get; } = [];

    public void Record(string contradiction) => Found.Add(contradiction);
}
