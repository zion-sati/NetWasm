// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// A repeatable sequence of numbers from a recorded seed.
internal sealed class DeterministicFuzzRandom(uint state)
{
    private uint _state = state == 0 ? 0x9e3779b9u : state;

    public int Next(int exclusiveMaximum)
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        _state ^= _state << 5;
        return (int)(_state % (uint)exclusiveMaximum);
    }
}
