// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;

namespace NetWasm.Compiler.ComponentModel;

// Runs wasm-opt with no more threads than its input module's size leaves memory for.
internal sealed class ThreadLimitedToolRunner(
    IConfiguredExternalToolRunner tools,
    IWasmOptThreadLimitSelector limits) : IExternalToolRunner
{
    private readonly IConfiguredExternalToolRunner _tools = tools ?? throw new ArgumentNullException(nameof(tools));
    private readonly IWasmOptThreadLimitSelector _limits = limits ?? throw new ArgumentNullException(nameof(limits));

    public ToolResult Run(string executable, IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ImmutableArray<string> values = [.. arguments];
        // The optimizer names its input module first.
        var input = values.IsEmpty ? null : new FileInfo(values[0]);
        return _tools.Run(new(executable, values, [])
        {
            EnvironmentVariables = input is { Exists: true } && _limits.SelectThreads(input.Length) is { } threads
                ? [new(WasmOptThreadLimitSelector.ThreadsVariable, threads.ToString(CultureInfo.InvariantCulture))]
                : [],
        });
    }
}
