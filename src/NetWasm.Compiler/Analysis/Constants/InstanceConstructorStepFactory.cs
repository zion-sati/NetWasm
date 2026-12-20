// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IInstanceConstructorStepFactory
{
    // An instance constructor's step for one walk: chained gives the fields a chained constructor of the same type sets
    // (null where it sets none); keeps, whether a base or chained constructor lets nothing see its object.
    IConstructorInstructionStep Create(Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps);
}

internal sealed class InstanceConstructorStepFactory(IFieldRepository fields) : IInstanceConstructorStepFactory
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public IConstructorInstructionStep Create(Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps) =>
        new InstanceConstructorStep(_fields, chained, keeps);
}
