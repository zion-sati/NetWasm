// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>
/// Reads the interfaces the generated host lets an app serve, with only the functions it calls or gives: a type for one it
/// never calls would ask the app for code that never runs.
/// </summary>
internal sealed class ServedWasiInterfaceReader : IWasiInterfaceReader
{
    private readonly FrozenDictionary<string, ImmutableArray<ServedWasiImport>> _served;

    public ServedWasiInterfaceReader(FrozenDictionary<string, ImmutableArray<ServedWasiImport>> served) =>
        _served = served ?? throw new ArgumentNullException(nameof(served));

    public ImmutableArray<WasiInterface> Read(WitDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var contracts = document.Interfaces.ToDictionary(contract => Unversioned(contract.Key), StringComparer.Ordinal);
        // Several packages have an interface of one name, such as types.
        var shared = contracts.Values.GroupBy(contract => contract.Name, StringComparer.Ordinal)
            .Where(named => named.Count() > 1).Select(named => named.Key).ToHashSet(StringComparer.Ordinal);
        WitInterface Contract(string key) => contracts.TryGetValue(key, out var contract)
            ? contract
            : throw new InvalidDataException($"The WIT has no interface '{key}'.");
        string Name(string key)
        {
            var contract = Contract(key);
            return WitTypeScriptName.Pascal(shared.Contains(contract.Name) ? $"{Package(contract)}-{contract.Name}" : contract.Name);
        }
        return
        [
            .. _served.OrderBy(served => served.Key, StringComparer.Ordinal)
                .Select(served => Describe(Contract(served.Key), served.Value, Name)),
        ];
    }

    private static WasiInterface Describe(WitInterface contract, ImmutableArray<ServedWasiImport> served, Func<string, string> name)
    {
        var contracts = contract.Functions.ToDictionary(function => function.Name, StringComparer.Ordinal);
        var functions = served.Select(import => contracts.TryGetValue(import.Name, out var declared)
                ? new WasiFunction(WitTypeScriptName.Camel(import.Name[(import.Name.LastIndexOfAny(['.', ']']) + 1)..]), declared)
                {
                    ClassesOf = import.ClassesOf is { } classes ? name(classes) : null,
                    GetsWholeStreams = import.GetsWholeStreams,
                    IsGiven = import.IsGiven,
                }
                : throw new InvalidDataException($"'{contract.Key}' has no function '{import.Name}'."))
            .OrderBy(function => function.Name, StringComparer.Ordinal).ToLookup(function => function.Contract.Kind.ResourceType);
        return new(name(Unversioned(contract.Key)), contract, [.. functions[null]])
        {
            Resources = functions.Where(methods => methods.Key is not null)
                .ToImmutableDictionary(methods => methods.Key!.Value, methods => methods.ToImmutableArray()),
        };
    }

    private static string Unversioned(string key) => key.Split('@')[0];

    private static string Package(WitInterface contract) => Unversioned(contract.Package).Split(':')[^1];
}
