// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Writes an asynchronous import. The program passes its task before the result's address, which stays unused: the
/// promise's outcome goes to the import's completion exports. What the function throws before it gives a promise is the
/// failure status.
/// </summary>
public sealed class AsyncHostImportWriter : IHostImportWriter
{
    private static readonly HostHelper Start = new("host-async-import.mjs", "startAsyncImport");

    private readonly IHostArgumentWriter _arguments;
    private readonly IHostSettlingWriter _settling;
    private readonly IHostStatusLineWriter _lines;

    public AsyncHostImportWriter(IHostArgumentWriter arguments, IHostSettlingWriter settling, IHostStatusLineWriter lines)
    {
        _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        _settling = settling ?? throw new ArgumentNullException(nameof(settling));
        _lines = lines ?? throw new ArgumentNullException(nameof(lines));
    }

    public HostExpression? Write(HostInteropImport import, string callee)
    {
        ArgumentNullException.ThrowIfNull(import);
        if (import.AsyncReturn is null) return null;
        var arguments = _arguments.Write(import.Parameters);
        var settle = _settling.Write(import.Result)
            ?? throw new InvalidOperationException($"A generated host does not complete a task with a '{import.Result}'.");
        var names = $"{{ resolve: {Quote(import.ResolveExport)}, reject: {Quote(import.RejectExport)}, cancel: {Quote(import.CancelExport)} }}";
        return new(_lines.Write(arguments.Names.Add("task"), $"startAsyncImport(host, task, {callee}({arguments.Values.Code}), {names}, {settle.Code})"),
            [Start, .. arguments.Values.Helpers, .. settle.Helpers]);
    }

    private static string Quote(string? name) => "\"" + JsonEncodedText.Encode(name
        ?? throw new InvalidOperationException("An asynchronous import has no completion export.")) + "\"";
}
