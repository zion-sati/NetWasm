// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>What one compile of the loaded compiler has that a new nwc's has not.</summary>
/// <param name="Held">The last compile, where it is in memory.</param>
/// <param name="Slot">Has the parsed assemblies, and takes what the next edit starts from.</param>
/// <param name="Work">Takes what may wait until the answer is given.</param>
/// <param name="ReportsProgress">Whether it prints the steps of the compile, as in a build. An edit is told in one line.</param>
internal sealed record ServedCompile(HeldCompile? Held, HeldCompileSlot Slot, WorkAfterAnswer Work, bool ReportsProgress = true);
