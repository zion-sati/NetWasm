// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes.Kinds;

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>
/// Writes a function's type. An async one may give its answer or a promise of it, and one with a result gives the value: it
/// throws the error.
/// </summary>
internal sealed class WasiFunctionTypeWriter : IWasiFunctionTypeWriter
{
    private readonly IWasiTypeExpressionWriter _types;

    public WasiFunctionTypeWriter(IWasiTypeExpressionWriter types) =>
        _types = types ?? throw new ArgumentNullException(nameof(types));

    public WasiFunctionType Write(WasiFunction function, WasiTypeScope scope)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(scope);
        var contract = function.Contract;
        var taken = scope with { Given = !function.IsGiven, WholeStreams = function.GetsWholeStreams };
        var parameters = contract.Parameters.Skip(function.IsMethod ? 1 : 0)
            .Select(parameter => $"{Name(parameter)}: {_types.Write(parameter.Type, taken)}");
        if (function.ClassesOf is { } classes) parameters = parameters.Append($"types: {classes}");
        var answered = scope with { Given = function.IsGiven };
        var answer = Value(contract.Result, answered) is { } value ? _types.Write(value, answered) : "void";
        if (contract.Kind.Name.StartsWith("async-", StringComparison.Ordinal)) answer = $"{answer} | Promise<{answer}>";
        return new(string.Join(", ", parameters), answer);
    }

    // TypeScript has a meaning of its own for a parameter named this.
    private static string Name(WitParameter parameter) => parameter.Name == "this" ? "self" : WitTypeScriptName.Camel(parameter.Name);

    private static WitTypeReference? Value(WitTypeReference? result, WasiTypeScope scope)
    {
        if (scope.Find(result, "result") is not { } cases) return result;
        var value = cases.GetProperty("ok");
        return value.ValueKind == JsonValueKind.Null ? null : WitTypeElement.Decode(value);
    }
}
