// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>Tells a body that depends on what the program's other methods are, which only a full compile knows.</summary>
internal interface IUndecidedBodyDetector
{
    // The method, its own program, and what the program it is edited in holds.
    bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program);
}
