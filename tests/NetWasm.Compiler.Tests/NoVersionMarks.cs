// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A program whose calls are no loop version's marks.
internal sealed class NoVersionMarks : IVersionMarkReader
{
    public static NoVersionMarks Instance { get; } = new();

    private NoVersionMarks()
    {
    }

    public int Read(CilInstruction instruction) => 0;
}
