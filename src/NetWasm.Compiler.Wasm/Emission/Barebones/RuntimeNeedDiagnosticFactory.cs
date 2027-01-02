// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Tells a method that needs the runtime, which is the program's error, from a compiler defect.
internal sealed class RuntimeNeedDiagnosticFactory(IMethodDefectExceptionFactory defects) : IMethodDefectExceptionFactory
{
    private readonly IMethodDefectExceptionFactory _defects = defects ?? throw new ArgumentNullException(nameof(defects));

    public CompilerException Create(MethodDefinitionModel method, CliTypeIdentity? declaringType, string work, Exception cause)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (cause is not MissingRuntimeFunctionException missing) return _defects.Create(method, declaringType, work, cause);
        var type = declaringType?.FullName ?? method.DeclaringType.ToString();
        return new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.BarebonesConstruct,
            $"a barebones program has no runtime, and this method needs the runtime function {missing.Symbol}",
            $"{type}.{method.Name}")
        {
            Context = new CompilerDiagnosticContext(method.Key),
        }, cause);
    }
}
