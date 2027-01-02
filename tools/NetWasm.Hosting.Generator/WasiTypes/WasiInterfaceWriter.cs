// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>
/// Writes a TypeScript interface of the functions and classes a WASI interface has, and a namespace of the same name with
/// its types, since two WASI interfaces may each have a type of one name.
/// </summary>
internal sealed class WasiInterfaceWriter : IWasiInterfaceWriter
{
    private readonly IWasiFunctionTypeWriter _functions;
    private readonly IWasiTypeBodyWriter _bodies;
    private readonly IWasiTypeExpressionWriter _expressions;

    public WasiInterfaceWriter(
        IWasiFunctionTypeWriter functions,
        IWasiTypeBodyWriter bodies,
        IWasiTypeExpressionWriter expressions)
    {
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));
        _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
        _expressions = expressions ?? throw new ArgumentNullException(nameof(expressions));
    }

    public string Write(WasiInterface declared, WasiTypeScope scope)
    {
        ArgumentNullException.ThrowIfNull(declared);
        ArgumentNullException.ThrowIfNull(scope);
        var source = new StringBuilder();
        source.Append(CultureInfo.InvariantCulture, $"  /** {declared.Contract.Key} */\n");
        var classes = declared.Contract.Types
            .Select(type => (Name: WitTypeScriptName.Pascal(type.Key), Functions: Functions(declared, type.Value).Where(function => !function.IsMethod).ToArray()))
            .Where(type => type.Functions.Length > 0).OrderBy(type => type.Name, StringComparer.Ordinal).ToArray();
        if (!declared.Functions.IsEmpty || classes.Length > 0)
        {
            source.Append(CultureInfo.InvariantCulture, $"  export interface {declared.Name} {{\n");
            foreach (var function in declared.Functions)
            {
                var type = _functions.Write(function, scope);
                source.Append(CultureInfo.InvariantCulture, $"    {function.Name}: ({type.Parameters}) => {type.Answer};\n");
            }
            foreach (var (name, functions) in classes)
            {
                source.Append(CultureInfo.InvariantCulture, $"    {name}: {{\n{WriteMembers(functions, scope)}    }};\n");
            }
            source.Append("  }\n");
        }
        if (declared.Contract.Types.IsEmpty) return source.ToString();
        source.Append(CultureInfo.InvariantCulture, $"  export namespace {declared.Name} {{\n");
        foreach (var (name, id) in declared.Contract.Types.OrderBy(type => type.Key, StringComparer.Ordinal))
        {
            var typeName = WitTypeScriptName.Pascal(name);
            source.Append(declared.Resources.ContainsKey(id)
                ? $"    interface {typeName} {{\n{WriteMembers(Functions(declared, id).Where(function => function.IsMethod), scope)}    }}\n"
                : $"    type {typeName} = {_bodies.Write(scope.Types[id], scope, _expressions)};\n");
        }
        return source.Append("  }\n").ToString();
    }

    // Methods, unlike functions in fields, let a class of the app's take what it needs of a parameter.
    private string WriteMembers(IEnumerable<WasiFunction> functions, WasiTypeScope scope)
    {
        var source = new StringBuilder();
        foreach (var function in functions)
        {
            var type = _functions.Write(function, scope);
            source.Append(CultureInfo.InvariantCulture, $"      {Member(function)}({type.Parameters}): {type.Answer};\n");
        }
        return source.ToString();
    }

    // Without quotes, a member called new is the constructor.
    private static string Member(WasiFunction function) =>
        function.IsConstructor ? "new" : function.Name == "new" ? "\"new\"" : function.Name;

    private static ImmutableArray<WasiFunction> Functions(WasiInterface declared, int resource) =>
        declared.Resources.TryGetValue(resource, out var functions) ? functions : [];
}
