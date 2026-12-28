// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Core.Types;

// Each instantiation of a generic type has its own statics and runs the class constructor for itself, so in
// `static Cache() => Cache<int>.Items = new int[4];` only Cache<int>'s run sets its own field: Cache<string>'s sets another
// type's and leaves its own null. A body read from the definition names its own type by the type's parameters, in order.
public sealed class OwnStaticFieldClassifier(IStaticFieldOwnerReader owners) : IOwnStaticFieldClassifier
{
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));

    public bool Classify(MethodDefinitionModel constructor, CliTypeIdentity? instantiation, CilInstruction access)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        ArgumentNullException.ThrowIfNull(access);
        var owner = _owners.Read(access);
        return instantiation is null
            ? owner.Type == constructor.DeclaringType && NamesItsOwnParameters(owner.Instantiation)
            : new StaticFieldOwner(constructor.DeclaringType, instantiation).Initializes(owner);
    }

    private static bool NamesItsOwnParameters(CliTypeIdentity? type) =>
        type?.Shape != CliTypeShape.GenericInstantiation ||
        type.TypeArguments.Select(static (argument, index) =>
            argument.Shape == CliTypeShape.GenericTypeParameter && argument.GenericParameterIndex == index).All(static own => own);
}
