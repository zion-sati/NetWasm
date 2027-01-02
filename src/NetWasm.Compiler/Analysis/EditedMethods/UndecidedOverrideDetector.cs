// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// An override that is not lowered declines such a request as it starts, where one reaches it. The program has the method that
/// requests when one of its calls does, and any override may be the one that runs. That none declines yet tells nothing: where
/// all are lowered, none has to.
/// </summary>
internal sealed class UndecidedOverrideDetector(IRuntimeAsyncMethodFinder request) : IUndecidedBodyDetector
{
    private readonly IRuntimeAsyncMethodFinder _request = request ?? throw new ArgumentNullException(nameof(request));

    public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(program);
        // Only a method that returns a task is awaited.
        return method.Method.Definition is { IsVirtual: true, IsRuntimeAsync: false } &&
            method.Method.Signature.ReturnSignatureType is var result &&
            (result.ElementType ?? result).FullName?.StartsWith("System.Threading.Tasks.", StringComparison.Ordinal) == true &&
            program.Methods.ContainsKey(_request.Find().Definition.Key);
    }
}
