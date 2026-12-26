// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>A body any of the detectors tells.</summary>
internal sealed class AnyUndecidedBodyDetector(ImmutableArray<IUndecidedBodyDetector> detectors) : IUndecidedBodyDetector
{
    public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program) =>
        detectors.Any(detector => detector.Detect(method, alone, program));
}
