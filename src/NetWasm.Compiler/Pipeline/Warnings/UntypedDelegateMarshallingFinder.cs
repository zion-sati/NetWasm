// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

// Once for each compiled method that calls a Marshal overload taking a Delegate or a Type: the conversion is
// compiled for the delegate types the program names, so there it throws PlatformNotSupportedException. .NET warns with IL3050
// at the same calls.
internal sealed class UntypedDelegateMarshallingFinder : IProgramWarningFinder
{
    public IEnumerable<ProgramWarning> Find(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        return program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .SelectMany(body => body.Facts.Instructions
                .Select(static instruction => instruction.Operand)
                .OfType<CilOperand.MethodInstance>()
                .Where(static callee => UntypedDelegateConversion.Is(callee.Value))
                .Select(callee => (Caller: symbols.Format(body.Method.Definition), callee.Value.Definition.Name)))
            .Distinct()
            .OrderBy(static call => call.Caller, StringComparer.Ordinal)
            .ThenBy(static call => call.Name, StringComparer.Ordinal)
            .Select(static call => new ProgramWarning(DiagnosticCode.UntypedDelegateMarshalling, call.Caller,
                $"{call.Caller}, or a method inlined into it, calls Marshal.{call.Name} without naming the delegate's type, so the build " +
                "cannot compile the conversion, and the call throws PlatformNotSupportedException. Call the generic overload with the " +
                "delegate's own type instead."));
    }
}
