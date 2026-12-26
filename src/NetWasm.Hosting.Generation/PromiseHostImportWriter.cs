// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// An import whose last two parameters are the delegates its promise calls, for the value and for a failure. JavaScript
/// does not get them.
/// </summary>
public sealed class PromiseHostImportWriter : IHostImportWriter
{
    private const int DelegateCount = 2;
    private static readonly HostHelper Subscribe = new("host-callbacks.mjs", "subscribePromise");
    private readonly IHostArgumentWriter _arguments;
    private readonly IHostCallbackWriter _callbacks;
    private readonly IHostAddressWriter _results;
    private readonly IHostStatusLineWriter _lines;

    public PromiseHostImportWriter(IHostArgumentWriter arguments, IHostCallbackWriter callbacks, IHostAddressWriter results,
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
        if (import.Result != HostCallbackTypes.Promise) return null;
        var given = import.Parameters.Length - DelegateCount;
        if (!HostCallbackTypes.Parameters(import).SequenceEqual([given, given + 1]))
        {
            throw new InvalidOperationException($"The import {import.Module}.{import.Name} does not end with the delegates of its promise.");
        }
        var arguments = _arguments.Write(import.Parameters[..given]);
        var outcomes = new[] { given, given + 1 }
            .Select(parameter => (Name: HostArgumentName.Of(parameter), Maker: _callbacks.Write(import, parameter))).ToArray();
        var body = $"subscribePromise(host, {_results.Write("result")}, [{string.Join(", ", outcomes.Select(outcome => $"[{outcome.Name}, {outcome.Maker.Code}]"))}], "
            + $"() => {callee}({arguments.Values.Code}))";
        return new(_lines.Write([.. arguments.Names, .. outcomes.Select(outcome => outcome.Name), "result"], body),
            [Subscribe, .. outcomes.SelectMany(outcome => outcome.Maker.Helpers), .. arguments.Values.Helpers]);
    }
}
