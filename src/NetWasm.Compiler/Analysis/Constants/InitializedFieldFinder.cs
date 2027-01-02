// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IInitializedFieldFinder
{
    // Of the candidates, those no load can find unset once a reachable constructor ran, in the candidates' order.
    IReadOnlyDictionary<EntityKey, FieldDefinitionModel> Find(IReadOnlyList<ManagedMethodBody> bodies,
        IReadOnlyDictionary<EntityKey, FieldDefinitionModel> candidates);
}

// An instance field is kept when every instance constructor of each reachable type whose chain holds it stores it
// before anything can see the object (IInstanceConstructorFieldStores, with the fields a chained constructor of the same
// type sets taken from the previous reading), and some reachable type's chain holds it. A static field is kept when
// every class constructor of its type stores it first (IClassConstructorFieldStores), and its type has a reachable one.
// A type whose constructor's code runs in another method has no constructor for it, so a method that creates objects
// itself (ICreatingMethodFinder) is read like one, for the fields of the types it creates (ICreatedObjectFieldStores).
// Whether a base or chained constructor keeps its object (IConstructorObjectKeeping) is read once per constructor and
// call; a cycle of constructors, which never returns, keeps nothing.
//
// Cost: each constructor read once per change of what its chained constructors store, which only lose fields; each
// method that creates objects read once.
internal sealed class InitializedFieldFinder(
    IInstanceConstructorFieldStores instanceStores,
    IConstructorObjectKeeping objectKeeping,
    IClassConstructorFieldStores classStores,
    ICreatingMethodFinder creatingMethods,
    ICreatedObjectFieldStores createdStores,
    IBaseTypeChainReader chains) : IInitializedFieldFinder
{
    private readonly IInstanceConstructorFieldStores _instanceStores = instanceStores ?? throw new ArgumentNullException(nameof(instanceStores));
    private readonly IConstructorObjectKeeping _objectKeeping = objectKeeping ?? throw new ArgumentNullException(nameof(objectKeeping));
    private readonly IClassConstructorFieldStores _classStores = classStores ?? throw new ArgumentNullException(nameof(classStores));
    private readonly ICreatingMethodFinder _creatingMethods = creatingMethods ?? throw new ArgumentNullException(nameof(creatingMethods));
    private readonly ICreatedObjectFieldStores _createdStores = createdStores ?? throw new ArgumentNullException(nameof(createdStores));
    private readonly IBaseTypeChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public IReadOnlyDictionary<EntityKey, FieldDefinitionModel> Find(IReadOnlyList<ManagedMethodBody> bodies,
        IReadOnlyDictionary<EntityKey, FieldDefinitionModel> candidates)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(candidates);
        var instance = candidates.Values.Where(static field => !field.IsStatic)
            .GroupBy(static field => field.DeclaringType)
            .ToDictionary(static group => group.Key, static group => group.Select(static field => field.Key).ToArray());
        var statics = candidates.Values.Where(static field => field.IsStatic)
            .GroupBy(static field => field.DeclaringType)
            .ToDictionary(static group => group.Key, static group => group.Select(static field => field.Key).ToArray());
        var failed = new HashSet<EntityKey>();
        var constructed = new HashSet<EntityKey>();
        var instanceConstructors = bodies.Where(static body => body.Method.Definition is { Name: ".ctor", IsStatic: false })
            .ToDictionary(static body => body.Method.CanonicalName, StringComparer.Ordinal);
        // Whether each constructor keeps its object, once each; a cycle of constructors (which never returns) keeps
        // nothing.
        var keeping = new Dictionary<string, bool>(StringComparer.Ordinal);
        var initialized = new HashSet<EntityKey>();
        foreach (var group in bodies.Where(static body => body.Method is { Definition.Name: ".ctor" or ".cctor", CreatesOnly: false })
            .GroupBy(static body => (body.Method.Definition.DeclaringType, body.Method.Definition.IsStatic)))
        {
            var (type, isStatic) = group.Key;
            var constructors = group.ToArray();
            if (isStatic)
            {
                if (!statics.TryGetValue(type, out var own)) continue;
                initialized.Add(type);
                var kept = constructors.Aggregate(own.ToImmutableHashSet(),
                    (set, constructor) => set.Intersect(_classStores.StoredFirst(constructor, own)));
                failed.UnionWith(own.Where(field => !kept.Contains(field)));
                continue;
            }
            // Its constructors are read for the fields of its base types too, which an object of it holds.
            var fields = Held(constructors[0].Method.DeclaringType);
            if (fields.Length == 0) continue;
            var stored = StoredByEvery(constructors, fields, Keeps);
            failed.UnionWith(fields.Where(field => !stored.Contains(field)));
        }
        foreach (var (method, types) in _creatingMethods.Find(bodies))
        {
            EntityKey[] fields = [.. types.SelectMany(Held).Distinct()];
            var stored = _createdStores.Stored(method, fields, Keeps);
            failed.UnionWith(fields.Where(field => !stored.Contains(field)));
        }
        return candidates
            .Where(pair => !failed.Contains(pair.Key) &&
                (pair.Value.IsStatic ? initialized : constructed).Contains(pair.Value.DeclaringType))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value);

        // The fields an object of the type holds, its base types' too; the types are constructed.
        EntityKey[] Held(CliTypeIdentity type)
        {
            var chain = _chains.Read(type).ToArray();
            constructed.UnionWith(chain);
            return [.. chain.SelectMany(owner => instance.GetValueOrDefault(owner) ?? [])];
        }

        bool Keeps(MethodInstanceModel constructor)
        {
            if (keeping.TryGetValue(constructor.CanonicalName, out var known)) return known;
            if (!instanceConstructors.TryGetValue(constructor.CanonicalName, out var body)) return false;
            keeping[constructor.CanonicalName] = false;
            return keeping[constructor.CanonicalName] = _objectKeeping.Keeps(body, Keeps);
        }
    }

    // The fields no load can find unset once any of the constructors ran, with the fields a chained constructor sets
    // taken from the previous reading: every constructor starts as setting every field, and readings only lose fields,
    // so this ends at the greatest answer (a cycle of constructors never returns).
    private ImmutableHashSet<EntityKey> StoredByEvery(ManagedMethodBody[] constructors, EntityKey[] fields,
        Func<MethodInstanceModel, bool> keeps)
    {
        var stored = constructors.ToDictionary(static body => body.Method.CanonicalName, _ => fields.ToImmutableHashSet(),
            StringComparer.Ordinal);
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var constructor in constructors)
            {
                var name = constructor.Method.CanonicalName;
                var now = _instanceStores.Stored(constructor, fields, callee => stored.GetValueOrDefault(callee.CanonicalName), keeps);
                if (now.Count == stored[name].Count) continue;
                stored[name] = now;
                changed = true;
            }
        }
        return stored.Values.Aggregate(fields.ToImmutableHashSet(), static (kept, next) => kept.Intersect(next));
    }
}
