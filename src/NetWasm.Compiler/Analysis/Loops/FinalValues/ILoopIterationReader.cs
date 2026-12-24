// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

/// <summary>One iteration of a loop that tests at its top and then runs straight through to its next test.</summary>
/// <param name="Stored">What each local or argument the iteration stores holds after it, in values from before it.</param>
internal sealed record LoopIteration(IReadOnlyDictionary<Slot, LinearForm> Stored);

internal interface ILoopIterationReader
{
    // The loop's iteration, or null when it branches, tests anywhere but at its top, or computes anything but linear
    // sums of int locals and arguments.
    LoopIteration? Read(LoopMethod method, NaturalLoop loop);
}
