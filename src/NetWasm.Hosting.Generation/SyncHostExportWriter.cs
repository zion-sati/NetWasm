// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes a synchronous export: a function that returns the call's result or throws its failure.</summary>
public sealed class SyncHostExportWriter : IHostExportWriter
{
    private readonly IHostExportFrameWriter _frame;
    private readonly IHostValueLifter _lifter;

    public SyncHostExportWriter(IHostExportFrameWriter frame, IHostValueLifter lifter)
    {
        _frame = frame ?? throw new ArgumentNullException(nameof(frame));
        _lifter = lifter ?? throw new ArgumentNullException(nameof(lifter));
    }

    public HostExpression? Write(HostInteropExport exported)
    {
        ArgumentNullException.ThrowIfNull(exported);
        if (exported.AsyncReturn is not null) return null;
        var names = string.Join(", ", exported.Parameters.Select((_, index) => $"a{index}"));
        return _frame.Write(exported, new($"function ({names}) {{ ", "", "arguments.length", "", Body, failure => $"throw {failure};"));

        HostExpression Body(string call)
        {
            if (exported.Result == "void") return new($"{call};");
            var result = _lifter.Lift(exported.Result, call)
                ?? throw new InvalidOperationException($"A generated host does not return a '{exported.Result}' from an export.");
            return result with { Code = $"return {result.Code};" };
        }
    }
}
