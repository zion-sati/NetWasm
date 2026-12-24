// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

// Warns once for each compiled method that calls a Marshal overload taking a Delegate or a Type: the conversion is
// compiled for the delegate types the program names, so there it throws PlatformNotSupportedException. .NET warns with IL3050
// at the same calls.
internal sealed class UntypedDelegateMarshallingReporter(ILogger<UntypedDelegateMarshallingReporter> logger)
    : IUntypedDelegateMarshallingReporter
{
    private static readonly Action<ILogger, string, string, Exception?> LogUntyped =
        LoggerMessage.Define<string, string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.UntypedDelegateMarshalling, "NW1029"),
            "{Caller}, or a method inlined into it, calls Marshal.{Method} without naming the delegate's type, so the build cannot compile the conversion, and " +
            "the call throws PlatformNotSupportedException. Call the generic overload with the delegate's own type instead.");

    public void Report(ReachableProgram program, ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        if (!logger.IsEnabled(LogLevel.Warning))
            return;
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values);
        var untyped = bodies.Select(static body => body.Method).Where(IsUntyped)
            .Select(static method => method.Definition.Key).ToHashSet();
        if (untyped.Count == 0)
            return;
        var calls = bodies
            .SelectMany(body => body.Body.Instructions
                .Select(static instruction => instruction.Operand)
                .OfType<CilOperand.MethodInstance>()
                .Select(static callee => callee.Value.Definition)
                .Where(callee => untyped.Contains(callee.Key))
                .Select(callee => (Caller: symbols.Format(body.Method.Definition), callee.Name)))
            .Distinct()
            .OrderBy(static call => call.Caller, StringComparer.Ordinal)
            .ThenBy(static call => call.Name, StringComparer.Ordinal);
        foreach (var (caller, method) in calls)
            LogUntyped(logger, caller, method, null);
    }

    private static bool IsUntyped(MethodInstanceModel method) => method is
    {
        DeclaringType.CoreLibFullName: "System.Runtime.InteropServices.Marshal",
        Definition: { GenericArity: 0, Name: "GetFunctionPointerForDelegate" or "GetDelegateForFunctionPointer" },
    };
}
