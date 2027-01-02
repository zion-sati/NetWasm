// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Writes createImports: it finds each JavaScript function the program calls, then gives the program one function an
/// import, by module, and each function it imports unchanged.
/// </summary>
public sealed class HostImportTableWriter : IHostTableWriter
{
    private readonly IHostCalleeWriter _callees;
    private readonly IHostImportWriter _imports;

    public HostImportTableWriter(IHostCalleeWriter callees, IHostImportWriter imports)
    {
        _callees = callees ?? throw new ArgumentNullException(nameof(callees));
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
    }

    public HostExpression Write(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var interop = request.Interop;
        var callees = new StringBuilder();
        var modules = new SortedDictionary<string, StringBuilder>(StringComparer.Ordinal) { [HostModuleName.Host] = new("      ...services,\n") };
        var helpers = ImmutableArray.CreateBuilder<HostHelper>();
        // Each line below gives the channel what its function throws.
        if (!interop.Imports.IsEmpty)
        {
            callees.Append("    openErrorChannel(host);\n");
            helpers.Add(new("host-error-services.mjs", "openErrorChannel"));
        }
        for (var index = 0; index < interop.Imports.Length; index++)
        {
            var import = interop.Imports[index];
            var callee = _callees.Write(import)
                ?? throw new InvalidOperationException($"A generated host has no function {import.Name}.");
            var line = _imports.Write(import, $"f{index}")
                ?? throw new InvalidOperationException($"A generated host does not serve the import {import.Module}.{import.Name}.");
            callees.Append(CultureInfo.InvariantCulture, $"    const f{index} = {callee.Code};\n");
            Add(import.Module, import.Name, line.Code);
            helpers.AddRange(callee.Helpers);
            helpers.AddRange(line.Helpers);
        }
        foreach (var import in request.Imports.Where(import => import.Module == HostModuleName.Host))
        {
            if (!HostRuntimeFunctions.OnDemand.TryGetValue(import.Name, out var function)) continue;
            Add(import.Module, import.Name, function.Code);
            helpers.AddRange(function.Helpers);
        }
        // The engine names one its module does not have.
        foreach (var import in request.UnchangedImports)
        {
            Add(import.Module, import.Name, $"hostModule(modules, {JavaScriptText.Quote(import.Module)})[{JavaScriptText.Quote(import.Name)}]");
            helpers.Add(new("host-function.mjs", "hostModule") { ReadsModules = true });
        }
        var code = new StringBuilder("(host, { modules, services, observeImport }) {\n").Append(callees).Append("    return {\n");
        foreach (var (module, lines) in modules) code.Append(CultureInfo.InvariantCulture, $"    [{JavaScriptText.Quote(module)}]: {{\n").Append(lines).Append("    },\n");
        return new(code.Append("    };\n  }").ToString(), helpers.ToImmutable());

        void Add(string module, string name, string function)
        {
            if (!modules.TryGetValue(module, out var lines)) modules.Add(module, lines = new());
            lines.Append(CultureInfo.InvariantCulture, $"      [{JavaScriptText.Quote(name)}]: {function},\n");
        }
    }
}
