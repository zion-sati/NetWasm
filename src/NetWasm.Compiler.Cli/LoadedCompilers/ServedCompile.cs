// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>What one compile of the loaded compiler has that a new nwc's has not.</summary>
/// <param name="Guard">Looks before each file is written.</param>
/// <param name="Held">The last compile, where it is in memory.</param>
/// <param name="Inputs">Takes the inputs it keeps, for the next edit.</param>
/// <param name="Work">Takes what may wait until the answer is given.</param>
internal sealed record ServedCompile(IProjectFilesGuard Guard, HeldCompile? Held, HeldInputs Inputs, WorkAfterAnswer Work);
