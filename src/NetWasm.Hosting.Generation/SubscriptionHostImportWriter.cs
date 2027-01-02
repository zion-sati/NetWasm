// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>An import that returns a JSSubscription, which owns the delegates the import takes.</summary>
public sealed class SubscriptionHostImportWriter : IHostImportWriter
{
    private static readonly HostHelper Subscribe = new("host-callbacks.mjs", "subscribe");
    private readonly IHostArgumentWriter _arguments;
    private readonly IHostCallbackWriter _callbacks;
    private readonly IHostAddressWriter _results;
    private readonly IHostStatusLineWriter _lines;

    public SubscriptionHostImportWriter(IHostArgumentWriter arguments, IHostCallbackWriter callbacks, IHostAddressWriter results,
        IHostStatusLineWriter lines)
    {
        _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
        _results = results ?? throw new ArgumentNullException(nameof(results));
        _lines = lines ?? throw new ArgumentNullException(nameof(lines));
    }

    public HostExpression? Write(HostInteropImport import, string callee)
    {
        ArgumentNullException.ThrowIfNull(import);
        if (import.Result != HostCallbackTypes.Subscription) return null;
        var arguments = _arguments.Write(import.Parameters);
        var owned = HostCallbackTypes.Parameters(import)
            .Select(parameter => (Name: HostArgumentName.Of(parameter), Maker: _callbacks.Write(import, parameter))).ToArray();
        // The functions take the names of the handles they stand for.
        var body = $"subscribe(host, {_results.Write("result")}, [{string.Join(", ", owned.Select(callback => $"[{callback.Name}, {callback.Maker.Code}]"))}], "
            + $"([{string.Join(", ", owned.Select(callback => callback.Name))}]) => {callee}({arguments.Values.Code}))";
        return new(_lines.Write(arguments.Names.Add("result"), body),
            [Subscribe, .. owned.SelectMany(callback => callback.Maker.Helpers), .. arguments.Values.Helpers]);
    }
}
