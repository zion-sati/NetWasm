// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

/// <summary>A sum a loop leaves in a local or argument.</summary>
/// <param name="Slot">The local or argument, which each iteration adds to.</param>
/// <param name="PerCounter">What each iteration adds for each unit of the counter.</param>
/// <param name="PerIteration">What each iteration adds besides, from values the loop does not change.</param>
internal sealed record LoopSum(Slot Slot, int PerCounter, LinearForm PerIteration);

/// <summary>What a counted loop leaves for the code after it, however many iterations it runs.</summary>
/// <param name="Counter">The counter, which changes by one each iteration.</param>
/// <param name="Start">The constant the counter starts at; null when it is no constant the loop's entry stores.</param>
/// <param name="Rises">Whether the counter goes up rather than down.</param>
/// <param name="Bound">The load of the value the counter ends at.</param>
/// <param name="Goes">The comparison of the counter with the bound that lets an iteration run; null when any two that
/// differ do.</param>
/// <param name="CounterRead">Whether the code after the loop reads the counter.</param>
/// <param name="Sums">The other values the code after the loop reads.</param>
internal sealed record LoopFinalValues(Slot Counter, int? Start, bool Rises, CilInstruction Bound, CilOperation? Goes, bool CounterRead,
    ImmutableArray<LoopSum> Sums);

internal interface ILoopFinalValuePlanner
{
    // The values the loop leaves in the locals and arguments read after it, or null when one of them has no closed form
    // or the number of iterations has none.
    LoopFinalValues? Plan(LoopMethod method, NaturalLoop loop, LoopIteration iteration, System.Func<Slot, bool> readAfter);
}
