// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Arguments are lowered in order, a failure becomes the caller's error before any handle is released, and the
/// program's event loop runs once the call has ended.
/// </summary>
public sealed class HostExportFrameWriter : IHostExportFrameWriter
{
    private static readonly HostHelper Failure = new("host-export-call.mjs", "exportFailure");

    private readonly IHostParameterWriter _parameters;
    private readonly HostCallEntry _entry;

    public HostExportFrameWriter(IHostParameterWriter parameters, HostCallEntry entry)
    {
        _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
        _entry = entry ?? throw new ArgumentNullException(nameof(entry));
    }

    public HostExpression Write(HostInteropExport exported, HostExportForm form)
    {
        ArgumentNullException.ThrowIfNull(exported);
        ArgumentNullException.ThrowIfNull(form);
        var name = "\"" + JsonEncodedText.Encode(exported.Name) + "\"";
        var parameters = exported.Parameters.Select((type, index) => _parameters.Write(type, $"a{index}", $"w{index}")
            ?? throw new InvalidOperationException($"A generated host does not pass a '{type}' to an export.")).ToArray();
        var variables = parameters.SelectMany(parameter => parameter.Variables).ToArray();
        var abandoned = parameters.Select(parameter => parameter.Abandon).OfType<string>().ToArray();
        var body = form.Body($"host.exports[{name}]({string.Join(", ", _entry.Arguments.Concat(variables))})");

        var code = new StringBuilder(form.Head).Append(form.Prologue)
            .Append(CultureInfo.InvariantCulture, $"{_entry.Start}, {name}, {form.ArgumentCount}, {parameters.Length}); ");
        if (variables.Length != 0) code.Append(CultureInfo.InvariantCulture, $"let {string.Join(", ", variables.Select(variable => $"{variable} = 0"))}; ");
        if (abandoned.Length != 0) code.Append("let entered = false; ");
        code.Append("try { ").Append(form.Guard);
        foreach (var parameter in parameters) code.Append(parameter.Lower).Append(' ');
        if (abandoned.Length != 0) code.Append("entered = true; ");
        code.Append(body.Code).Append(" } catch (error) { ").Append(form.Fail($"exportFailure(host, {name}, error)")).Append(" } finally { ");
        foreach (var release in parameters.Select(parameter => parameter.Release).OfType<string>()) code.Append(release).Append(' ');
        if (abandoned.Length != 0) code.Append(CultureInfo.InvariantCulture, $"if (!entered) {{ {string.Join(" ", abandoned)} }} ");
        code.Append(_entry.End).Append(" } }");
        return new(code.ToString(), [_entry.Helper, Failure, .. parameters.SelectMany(parameter => parameter.Helpers), .. body.Helpers]);
    }
}
