// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Writes an import whose values are all scalars: the program passes and takes them as Wasm values, and what the
/// function throws unwinds into the program, which raises JSException.
/// </summary>
public sealed class DirectHostImportWriter : IHostImportWriter
{
    private readonly IHostArgumentWriter _arguments;
    private readonly IHostValueLowerer _lowerer;

    public DirectHostImportWriter(IHostArgumentWriter arguments, IHostValueLowerer lowerer)
    {
        _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        _lowerer = lowerer ?? throw new ArgumentNullException(nameof(lowerer));
    }

    public HostExpression? Write(HostInteropImport import, string callee)
    {
        ArgumentNullException.ThrowIfNull(import);
        if (import.Call == JavaScriptDirectImport.StatusCall) return null;
        var arguments = _arguments.Write(import.Parameters);
        var call = $"{callee}({arguments.Values.Code})";
        // A void import returns nothing, whatever the function returned.
        var result = import.Result == "void" ? new HostExpression(call) : _lowerer.Lower(import.Result, call)
            ?? throw new InvalidOperationException($"A generated host does not return a '{import.Result}' directly.");
        var body = import.Result == "void" ? result.Code : $"return {result.Code}";
        return new($"({string.Join(", ", arguments.Names)}) => {{ try {{ {body}; }} catch (error) {{ host.errors.captureThrow(error); throw error; }} }}",
            [.. arguments.Values.Helpers, .. result.Helpers]);
    }
}
