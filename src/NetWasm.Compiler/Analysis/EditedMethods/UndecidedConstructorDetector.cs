// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// For a collector with generations a constructor records no store into an object that is young when it starts, and whether it is
/// depends on every reference to the constructor (<see cref="Generations.IYoungConstructorProver"/>).
/// </summary>
internal sealed class UndecidedConstructorDetector : IUndecidedBodyDetector
{
    public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program)
    {
        ArgumentNullException.ThrowIfNull(method);
        return ConstructorReceivers.IsInstanceConstructor(method.Method);
    }
}
