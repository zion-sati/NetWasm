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

internal sealed class InstanceConstructorStepFactory(
    IBaseConstructedFieldReader baseConstructed,
    IConstructorFieldAccessRecorder accesses,
    IConstructorEscapeRecorder escapes,
    IConstructorCallReader calls) : IInstanceConstructorStepFactory
{
    private readonly IBaseConstructedFieldReader _baseConstructed = baseConstructed ?? throw new ArgumentNullException(nameof(baseConstructed));
    private readonly IConstructorFieldAccessRecorder _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IConstructorEscapeRecorder _escapes = escapes ?? throw new ArgumentNullException(nameof(escapes));
    private readonly IConstructorCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public IConstructorInstructionStep Create(Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps) =>
        new InstanceConstructorStep(_baseConstructed, _accesses, _escapes, _calls, chained, keeps);
}
