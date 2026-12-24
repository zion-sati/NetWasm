// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public sealed class HostCallbackWriter : IHostCallbackWriter
{
    private readonly Dictionary<(string Module, string Import, int Parameter), HostInteropCallback> _callbacks;
    private readonly IHostExportWriter _functions;

    /// <param name="callbacks">The manifest's callbacks.</param>
    /// <param name="functions">Writes a delegate's function, which passes and returns what an export does.</param>
    public HostCallbackWriter(IEnumerable<HostInteropCallback> callbacks, IHostExportWriter functions)
    {
        ArgumentNullException.ThrowIfNull(callbacks);
        _callbacks = callbacks.ToDictionary(callback => (callback.Module, callback.ImportName, callback.ParameterIndex));
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    }

    public HostExpression Write(HostInteropImport import, int parameter)
    {
        ArgumentNullException.ThrowIfNull(import);
        if (!_callbacks.TryGetValue((import.Module, import.Name, parameter), out var callback)
            || _functions.Write(new(callback.ExportName, callback.Parameters, callback.Result)) is not { } function)
        {
            throw new InvalidOperationException($"A generated host has no function for the delegate {parameter} of {import.Module}.{import.Name}.");
        }
        return function with { Code = $"callback => {function.Code}" };
    }
}
