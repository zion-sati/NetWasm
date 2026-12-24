// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IBuiltWithoutILBaseTypes
{
    // Whether some object the compiler or runtime builds without an IL constructor has the type's fields: the type is
    // one such object's type or a base type of one.
    bool Contains(EntityKey type);
}

// The types whose objects the compiler or runtime builds without their IL constructors (strings, type objects,
// exceptions, delegates and tasks: InstanceFieldDefaults.BuiltWithoutIL; the member descriptors, JSObject and
// JSSubscription, every field of which it fills: RuntimeWrittenFields.WholeTypeNames), with all their base types: a
// field a base type declares (MemberInfo's, which a type object or member descriptor has) is in such an object too, and
// holds whatever the builder left there. All are CoreLib's, found by name once, on first use.
internal sealed class BuiltWithoutILBaseTypes(
    ITypeFinder types,
    ITypeIdentityResolver typeIdentities,
    IBaseTypeChainReader chains) : IBuiltWithoutILBaseTypes
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly IBaseTypeChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));
    private HashSet<EntityKey>? _keys;

    public bool Contains(EntityKey type) => (_keys ??= Resolve()).Contains(type);

    private HashSet<EntityKey> Resolve()
    {
        var keys = new HashSet<EntityKey>();
        foreach (var name in InstanceFieldDefaults.BuiltWithoutIL) Add(name);
        foreach (var name in RuntimeWrittenFields.WholeTypeNames) Add(name);
        return keys;

        void Add(string name)
        {
            foreach (var key in _chains.Read(_typeIdentities.GetTypeIdentity(_types.FindType(name, "a field whose value is known").Key)))
            {
                if (!keys.Add(key)) return;
            }
        }
    }
}
