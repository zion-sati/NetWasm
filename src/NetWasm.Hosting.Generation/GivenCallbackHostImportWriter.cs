// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Adds to another writer's line that JavaScript owns the delegates it takes.</summary>
public sealed class GivenCallbackHostImportWriter : IHostImportWriter
{
    private static readonly HostHelper Giving = new("host-callbacks.mjs", "givingCallbacks");
    private readonly IHostImportWriter _imports;
    private readonly IHostArgumentWriter _arguments;
    private readonly IHostCallbackWriter _callbacks;
    private readonly HostInteropStatusAbi _status;

    public GivenCallbackHostImportWriter(IHostImportWriter imports, IHostArgumentWriter arguments, IHostCallbackWriter callbacks,
        HostInteropStatusAbi status)
    {
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
        _status = status ?? throw new ArgumentNullException(nameof(status));
    }

    public HostExpression? Write(HostInteropImport import, string callee)
    {
        ArgumentNullException.ThrowIfNull(import);
        var line = _imports.Write(import, callee);
        var parameters = HostCallbackTypes.Parameters(import);
        if (line is null || parameters.IsEmpty) return line;
        var names = _arguments.Write(import.Parameters).Names;
        var makers = parameters.Select(parameter =>
            (Position: names.IndexOf(HostArgumentName.Of(parameter)), Maker: _callbacks.Write(import, parameter))).ToArray();
        return new($"givingCallbacks(host, {_status.SuccessStatus}, [{string.Join(", ", makers.Select(maker => $"[{maker.Position}, {maker.Maker.Code}]"))}], {line.Code})",
            [Giving, .. makers.SelectMany(maker => maker.Maker.Helpers), .. line.Helpers]);
    }
}
