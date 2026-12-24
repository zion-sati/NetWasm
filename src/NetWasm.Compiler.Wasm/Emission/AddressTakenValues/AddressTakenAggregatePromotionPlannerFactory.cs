// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

internal static class AddressTakenAggregatePromotionPlannerFactory
{
    public static AddressTakenAggregatePromotionPlanner Create(
        IFieldRepository fieldRepository,
        ITypeDefinitionResolver typeDefinitions,
        IValueLayoutProvider values,
        IInstanceFieldLayoutProvider fields) =>
        new(
            new AggregateLocalFinder(values, new PromotableAggregateDecider()),
            new BlockOriginTracker(
                new DirectCallEffectApplier(),
                new AggregateFieldOriginApplier(
                    new AggregateFieldProjectionReader(fieldRepository, typeDefinitions, values, fields)),
                new UnmodeledInstructionApplier(new ProducedValueCounter())),
            new AggregatePromotionAssembler(
                new AggregateStorageSlotSelector(),
                new ProjectionTrafficDecider(),
                new AggregateSynchronizationPlanner()));
}
