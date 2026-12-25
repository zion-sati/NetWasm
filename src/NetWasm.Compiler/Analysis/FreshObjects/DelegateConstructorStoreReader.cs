// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// A delegate's constructor has no body: the compiler writes the target and the method's number into the new delegate, and
// its other fields keep their defaults. So a delegate a method makes is followed like any other object it makes, and a read
// of its target is the object it was made over.
internal sealed class DelegateConstructorStoreReader : IConstructorFieldStoreReader
{
    private readonly IConstructorFieldStoreReader _constructors;
    private readonly IDelegateMethodClassifier _delegateMethods;
    private readonly Lazy<ImmutableArray<ConstructorFieldStore>> _stores;

    public DelegateConstructorStoreReader(
        IConstructorFieldStoreReader constructors,
        IDelegateMethodClassifier delegateMethods,
        ITypeFinder types,
        IFieldRepository fields)
    {
        _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
        _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(fields);
        _stores = new(() =>
        {
            var declared = types.FindType("System.Delegate", "a delegate").Fields.Select(fields.GetField).ToArray();
            return [Store("_target", 0), Store("MethodId", 1)];

            ConstructorFieldStore Store(string name, int argument)
            {
                var field = declared.ContractMember(field => field.Name == name, "System.Delegate", name);
                return new(field.Key, field.SignatureType, argument, null);
            }
        });
    }

    public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        return _delegateMethods.Classify(constructor) == DelegateMethodKind.Constructor ? _stores.Value : _constructors.Read(constructor);
    }
}
