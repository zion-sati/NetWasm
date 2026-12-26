// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

internal interface IStructLoopMethodWriter
{
    // The method `name`, which takes the struct and a count and returns an int.
    string Write(DeterministicFuzzRandom random, StructLoopShape shape, string name);
}
