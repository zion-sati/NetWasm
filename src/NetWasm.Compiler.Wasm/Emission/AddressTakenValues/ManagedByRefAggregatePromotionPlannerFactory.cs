// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

internal static class ManagedByRefAggregatePromotionPlannerFactory
{
    public static ManagedByRefAggregatePromotionPlanner Create(
        IFieldRepository fieldRepository,
        ITypeDefinitionResolver typeDefinitions,
        IValueLayoutProvider values,
        IInstanceFieldLayoutProvider fields,
        IArgumentSignatureTypeResolver argumentTypes,
        ICilTypeOperandResolver typeOperands,
        IRuntimeIntrinsicRegistry intrinsics,
        ITypeRepository types,
        IMethodRepository methods) =>
        new(
            new ByRefAggregateParameterFinder(argumentTypes, values, new PromotableAggregateDecider()),
            new ByRefBlockOriginTracker(
                new ByRefFieldOriginApplier(
                    new AggregateFieldProjectionReader(fieldRepository, typeDefinitions, values, fields)),
                new ByRefObjectOriginApplier(typeOperands, values),
                new ByRefCallPurityDecider(intrinsics),
                new ByRefMemoryChangeDecider(new StaticFieldOwnerReader(fieldRepository), types, methods),
                new UnmodeledInstructionApplier(new ProducedValueCounter())),
            new ByRefAggregatePromotionAssembler(new AggregateStorageSlotSelector(), new ProjectionTrafficDecider()));
}
