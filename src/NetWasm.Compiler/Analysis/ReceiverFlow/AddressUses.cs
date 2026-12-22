// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The addresses one method body computes and how the body uses them, as the summarizer meets them
// (RECEIVER_TYPE_FLOW_DESIGN.md, 11.6): views of a struct as data, what is stored into the locals, parameters and join
// slots that hold addresses, and each use of an address. What a variable holds is known only once the body is read,
// since a loop's load comes before its store in block order: IAddressUseResolver resolves the uses then.
internal sealed class AddressUses
{
    private readonly Dictionary<AddressVariable, int> _variables = [];
    private readonly List<AddressSite> _sites = [];
    private readonly List<List<ImmutableArray<AddressOrigin>>> _stores = [];
    private readonly List<ImmutableArray<AddressOrigin>> _used = [];
    private readonly List<AddressAccess> _accesses = [];
    private readonly List<AddressMove> _moves = [];
    private readonly List<(ImmutableArray<AddressOrigin> Address, CliTypeIdentity Type)> _pointerViews = [];
    private readonly List<(ImmutableArray<AddressOrigin> Address, CliTypeIdentity? Type)> _escapes = [];

    // The sites that take an address and give another, by the number their origins carry.
    internal IReadOnlyList<AddressSite> Sites => _sites;

    internal IReadOnlyList<ImmutableArray<AddressOrigin>> UsedAddresses => _used;

    internal IReadOnlyList<AddressAccess> Accesses => _accesses;

    internal IReadOnlyList<AddressMove> Moves => _moves;

    internal IReadOnlyList<(ImmutableArray<AddressOrigin> Address, CliTypeIdentity Type)> PointerViews => _pointerViews;

    internal IReadOnlyList<(ImmutableArray<AddressOrigin> Address, CliTypeIdentity? Type)> Escapes => _escapes;

    // What an address flows through: the sites are nodes 0 to S - 1, and the variables follow.
    internal int NodeCount => _sites.Count + _stores.Count;

    // A view of a struct as data or back, at one call, from the address it was given.
    internal ImmutableArray<AddressOrigin> View(CliTypeIdentity viewed, ImmutableArray<AddressOrigin> argument)
    {
        _sites.Add(new(viewed, [argument]));
        return [new AddressOrigin.View(_sites.Count - 1)];
    }

    // An address a whole number of step values, or any number of bytes where step is null, away from the argument's:
    // memory of a type other than step is entered off the boundaries of its values.
    internal ImmutableArray<AddressOrigin> Offset(CliTypeIdentity? step, ImmutableArray<AddressOrigin> argument)
    {
        _sites.Add(new(null, [argument], Shifts: true, Step: step));
        return [new AddressOrigin.Offset(_sites.Count - 1)];
    }

    internal ImmutableArray<AddressOrigin> Load(AddressVariable variable) => [new AddressOrigin.Variable(Id(variable))];

    internal void Store(AddressVariable variable, ImmutableArray<AddressOrigin> value) => _stores[Id(variable)].Add(value);

    // A use the summarizer does not model.
    internal void Used(ImmutableArray<AddressOrigin> address)
    {
        if (!address.IsDefaultOrEmpty) _used.Add(address);
    }

    // A load or store of a type through the address. Through data, the value was taken from, or given to, the data
    // references location, whatever memory the address turns out to point into.
    internal void Accessed(ImmutableArray<AddressOrigin> address, CliTypeIdentity type, bool write, bool throughData = false)
    {
        if (!address.IsDefaultOrEmpty) _accesses.Add(new(address, type, write, throughData));
    }

    // An address that leaves the body for a place that reads and writes it as the type (a by-reference argument,
    // return or field), or as anything where the type is null (a pointer or a number stored, passed or returned).
    internal void Escaped(ImmutableArray<AddressOrigin> address, CliTypeIdentity? type)
    {
        if (!address.IsDefaultOrEmpty) _escapes.Add((address, type));
    }

    internal void Moved(ImmutableArray<AddressOrigin> destination, ImmutableArray<AddressOrigin> source) =>
        _moves.Add(new(destination, source));

    // A pointer used as an address of a struct (read or written through, or given a by-reference place of it): the
    // memory it points into is viewed as the struct, unless it is the struct's own or none (a null pointer).
    internal void ViewedAs(ImmutableArray<AddressOrigin> address, CliTypeIdentity type) => _pointerViews.Add((address, type));

    // What flows into a node: a site's argument, or each value stored into a variable.
    internal List<ImmutableArray<AddressOrigin>> Origins(int node) =>
        node < _sites.Count ? _sites[node].Argument : _stores[node - _sites.Count];

    // A site's or variable's node; memory and constants have none.
    internal int? Node(AddressOrigin origin) => origin switch
    {
        AddressOrigin.View view => view.Site,
        AddressOrigin.Offset offset => offset.Site,
        AddressOrigin.Variable variable => _sites.Count + variable.Index,
        _ => null,
    };

    private int Id(AddressVariable variable)
    {
        if (!_variables.TryGetValue(variable, out var id))
        {
            id = _stores.Count;
            _variables.Add(variable, id);
            _stores.Add([]);
        }
        return id;
    }
}
