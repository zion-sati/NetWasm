// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Serves what a program waits with: a timer, and the Component Model's own functions for waiting. Only a program that
/// imports something that waits gets the parts that wait. Every other import is the next writer's.
/// </summary>
public sealed class WaitingWasiFunctionWriter : IHostWasiFunctionWriter
{
    private const string RootModule = "$root";
    private const string TimerInterface = "wasi:clocks/monotonic-clock";
    private const string TimerFunction = "[async-lower]wait-for";

    private static readonly HostWasiFunction Timer = new(new("waitFor(waits.subtasks)", [new("host-wasi-timer.mjs", "waitFor")]), HostWasiStates.Waits);

    // For a program whose every call completes at once, which never calls them.
    private static readonly HostWasiFunction Unexpected = new(new("unexpectedWait", [new("host-wasi-wait.mjs", "unexpectedWait")]), null);

    private static readonly FrozenDictionary<string, HostWasiFunction> Functions = new Dictionary<string, HostWasiFunction>(StringComparer.Ordinal)
    {
        ["[subtask-cancel]"] = new(new("waits.subtasks.cancel"), HostWasiStates.Waits),
        ["[subtask-drop]"] = new(new("waits.subtasks.drop"), HostWasiStates.Waits),
        ["[waitable-join]"] = new(new("waits.waitables.join"), HostWasiStates.Waits),
        ["[waitable-set-new]"] = new(new("waits.waitables.createSet"), HostWasiStates.Waits),
        ["[waitable-set-wait]"] = new(new("waits.waitables.waitInPlace"), HostWasiStates.Waits),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly IHostWasiFunctionWriter _others;

    public WaitingWasiFunctionWriter(IHostWasiFunctionWriter others) =>
        _others = others ?? throw new ArgumentNullException(nameof(others));

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(import);
        if (IsTimer(import)) return Timer;
        if (import.Module != RootModule || !Functions.TryGetValue(import.Name, out var function)) return _others.Write(request, import);
        return request.Waits ? function : Unexpected;
    }

    private static bool IsTimer(WasmFunctionImport import) => import.Name == TimerFunction && import.WasiInterface == TimerInterface;
}
