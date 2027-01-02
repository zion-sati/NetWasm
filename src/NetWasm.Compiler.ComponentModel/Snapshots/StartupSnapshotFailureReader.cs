// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.Snapshots;

// wasm-ctor-eval ends normally when it stops early, and prints lines such as
// "  ...stopping (in block) since could not eval: call import: env.now".
public sealed class StartupSnapshotFailureReader : IStartupSnapshotFailureReader
{
    private const string Report = "...";
    private const string Stopping = "stopping";
    private const string CouldNotEvaluate = "could not eval: ";
    private const string GrowMemory = "grow memory";

    public StartupSnapshotFailure Read(ToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        foreach (var line in (result.StandardOutput + "\n" + result.StandardError).Split('\n', StringSplitOptions.TrimEntries))
        {
            // "...stopping since could not eval: X", or "...partial evalling successful, but stopping since could not
            // eval: X" and then a bare "...stopping": the first one says why.
            if (!line.StartsWith(Report, StringComparison.Ordinal) || !line.Contains(Stopping, StringComparison.Ordinal))
            {
                continue;
            }
            var evaluated = line.IndexOf(CouldNotEvaluate, StringComparison.Ordinal);
            var reason = evaluated < 0 ? line.TrimStart('.') : line[(evaluated + CouldNotEvaluate.Length)..];
            return new(reason, string.Equals(reason, GrowMemory, StringComparison.Ordinal));
        }
        return new("wasm-ctor-eval gave no reason", false);
    }
}
