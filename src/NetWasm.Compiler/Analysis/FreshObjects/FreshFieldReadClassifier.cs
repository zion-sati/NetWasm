// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// Most bodies that make objects read fields of others only.
internal sealed class FreshFieldReadClassifier(
    IAccessedFieldReader fields,
    ICalledMethodResolver calledMethods,
    IFollowedConstructorReader constructors,
    IBaseTypeChainReader chains) : IFreshFieldReadClassifier
{
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFollowedConstructorReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly IBaseTypeChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public bool Classify(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var owners = new HashSet<EntityKey>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operation == CilOperation.LoadField) owners.Add(_fields.Read(instruction).Owner);
        }
        return owners.Count > 0 && body.Instructions.Any(instruction => instruction.Operation == CilOperation.NewObject &&
            _calledMethods.Resolve(instruction) is { } constructor && _constructors.Read(constructor) is not null &&
            _chains.Read(constructor.DeclaringType).Any(owners.Contains));
    }
}
