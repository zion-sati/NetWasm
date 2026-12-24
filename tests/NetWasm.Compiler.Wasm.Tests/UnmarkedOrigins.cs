// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

// The array access origins of a program whose calls are no loop version's marks.
internal static class UnmarkedOrigins
{
    public static ArrayAccessOriginCollector Instance { get; } = new(new NoMarks());

    private sealed class NoMarks : IVersionMarkReader
    {
        public int Read(CilInstruction instruction) => 0;
    }
}
