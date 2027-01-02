// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Writes a synchronous import that returns a status and stores its result at the address the program passes last. What
/// the function throws, or a result its type does not take, is the failure status, and the program raises JSException.
/// </summary>
public sealed class StatusHostImportWriter : IHostImportWriter
{
    private readonly IHostArgumentWriter _arguments;
    private readonly IHostResultWriter _results;
    private readonly IHostAddressWriter _addresses;
    private readonly IHostStatusLineWriter _lines;

    public StatusHostImportWriter(IHostArgumentWriter arguments, IHostResultWriter results, IHostAddressWriter addresses,
        IHostStatusLineWriter lines)
    {
        _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        _results = results ?? throw new ArgumentNullException(nameof(results));
        _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
        _lines = lines ?? throw new ArgumentNullException(nameof(lines));
    }

    public HostExpression? Write(HostInteropImport import, string callee)
    {
        ArgumentNullException.ThrowIfNull(import);
        if (import.Call != JavaScriptDirectImport.StatusCall || import.AsyncReturn is not null) return null;
        var arguments = _arguments.Write(import.Parameters);
        var call = $"{callee}({arguments.Values.Code})";
        var body = import.Result == "void" ? new HostExpression(call) : _results.Write(import.Result, _addresses.Write("result"), call)
            ?? throw new InvalidOperationException($"A generated host does not store a '{import.Result}' result.");
        return new(_lines.Write(arguments.Names.Add("result"), body.Code),
            [.. arguments.Values.Helpers, .. body.Helpers]);
    }
}
