// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Writes an asynchronous export: a function that returns a promise of its task's result and takes an abort signal after
/// its arguments.
/// </summary>
public sealed class AsyncHostExportWriter : IHostExportWriter
{
    private static readonly HostHelper Observe = new("host-async-export.mjs", "observeTask");
    private static readonly HostHelper TakeSignal = new("host-call-signal.mjs", "takeSignal");

    private readonly IHostExportFrameWriter _frame;
    private readonly IHostValueLifter _lifter;

    public AsyncHostExportWriter(IHostExportFrameWriter frame, IHostValueLifter lifter)
    {
        _frame = frame ?? throw new ArgumentNullException(nameof(frame));
        _lifter = lifter ?? throw new ArgumentNullException(nameof(lifter));
    }

    public HostExpression? Write(HostInteropExport exported)
    {
        ArgumentNullException.ThrowIfNull(exported);
        if (exported.AsyncReturn is null) return null;
        var names = string.Join(", ", exported.Parameters.Select((_, index) => $"a{index}"));
        // The arguments are counted, so they arrive as a list, and the options are taken off its end.
        var prologue = $"const signal = takeSignal(given, {exported.Parameters.Length}); "
            + (exported.Parameters.IsEmpty ? "" : $"const [{names}] = given; ");
        return _frame.Write(exported, new("(...given) => { ", prologue, "given.length",
            "if (signal?.aborted) return Promise.reject(signal.reason); ", Body, failure => $"return Promise.reject({failure});"));

        HostExpression Body(string call)
        {
            var result = exported.Result == "void" ? new HostExpression("null") : LiftFunction();
            var helpers = $"{{ status: {Quote(exported.StatusExport)}, {(exported.Result == "void" ? "" : $"result: {Quote(exported.ResultExport)}, ")}watch: {Quote(exported.WatchExport)}, complete: {Quote(exported.CompleteExport)} }}";
            return new($"return observeTask(host, {Quote(exported.Name)}, {helpers}, {call}, signal, {result.Code});",
                [Observe, TakeSignal, .. result.Helpers]);
        }

        HostExpression LiftFunction()
        {
            var lifted = _lifter.Lift(exported.Result, "value")
                ?? throw new InvalidOperationException($"A generated host does not return a '{exported.Result}' from an export.");
            return lifted with { Code = $"value => {lifted.Code}" };
        }
    }

    private static string Quote(string? name) => "\"" + JsonEncodedText.Encode(name
        ?? throw new InvalidOperationException("An asynchronous export has no helper export.")) + "\"";
}
