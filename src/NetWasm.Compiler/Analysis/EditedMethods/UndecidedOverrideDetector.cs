// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// An override that is not lowered declines such a request as it starts, where one reaches it. The program has the method that
/// declines when an override of it does, and any override may be the one.
/// </summary>
internal sealed class UndecidedOverrideDetector(IDeclineMethodFinder decline) : IUndecidedBodyDetector
{
    private readonly IDeclineMethodFinder _decline = decline ?? throw new ArgumentNullException(nameof(decline));

    public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(program);
        // Only a method that returns a task is awaited.
        return method.Method.Definition is { IsVirtual: true, IsRuntimeAsync: false } &&
            method.Method.Signature.ReturnSignatureType is var result &&
            (result.ElementType ?? result).FullName?.StartsWith("System.Threading.Tasks.", StringComparison.Ordinal) == true &&
            program.Methods.ContainsKey(_decline.Find().Definition.Key);
    }
}
