// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes createWasiImports: the WASI functions the final module imports, by module, and the state they share.</summary>
public sealed class HostWasiTableWriter : IHostTableWriter
{
    private readonly IHostWasiFunctionWriter _functions;

    public HostWasiTableWriter(IHostWasiFunctionWriter functions) =>
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));

    public HostExpression Write(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var bits = request.Interop.TargetLayout.ManagedReferenceSize * 8;
        var states = new SortedDictionary<string, HostWasiState>(StringComparer.Ordinal);
        var modules = new SortedDictionary<string, StringBuilder>(StringComparer.Ordinal);
        var helpers = ImmutableArray.CreateBuilder<HostHelper>();
        foreach (var import in request.CanonicalImports)
        {
            // What no writer has was refused before.
            if (_functions.Write(request, import) is not { } function) continue;
            if (!modules.TryGetValue(import.Module, out var lines)) modules.Add(import.Module, lines = new());
            lines.Append(CultureInfo.InvariantCulture, $"      [{JavaScriptText.Quote(import.Name)}]: {function.Code.Code},\n");
            helpers.AddRange(function.Code.Helpers);
            for (var state = function.State; state is not null && states.TryAdd(state.Variable, state); state = state.Needs)
            {
                helpers.AddRange(state.Creation.Helpers);
            }
        }
        var code = new StringBuilder("(host, wasi) {\n");
        if (modules.Count != 0)
        {
            helpers.Add(new("host-canonical-memory.mjs", $"createCanonicalMemory{bits}"));
            code.Append(CultureInfo.InvariantCulture, $"    const canonical = createCanonicalMemory{bits}(host);\n");
        }
        // The sort is stable, so states of one depth stay in the order of their names.
        foreach (var state in states.Values.OrderBy(state => state.Depth)) code.Append(CultureInfo.InvariantCulture, $"    const {state.Variable} = {state.Creation.Code};\n");
        code.Append("    return {\n");
        foreach (var (module, lines) in modules) code.Append(CultureInfo.InvariantCulture, $"    [{JavaScriptText.Quote(module)}]: {{\n").Append(lines).Append("    },\n");
        return new(code.Append("    };\n  }").ToString(), helpers.ToImmutable());
    }
}
