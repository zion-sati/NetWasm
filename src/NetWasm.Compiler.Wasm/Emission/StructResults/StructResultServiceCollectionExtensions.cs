// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

internal static class StructResultServiceCollectionExtensions
{
    public static IServiceCollection AddStructResults(this IServiceCollection services)
    {
        // A value type of at most four scalar fields is returned in results and passed by its fields.
        services.TryAddSingleton<IStructResultClassifier, StructResultClassifier>();
        services.TryAddSingleton<IStructResultScratchPlanner, StructResultScratchPlanner>();
        services.TryAddSingleton<IStructResultEmitter, StructResultEmitter>();
        services.TryAddSingleton<IValueTypeArgumentConventionFactory, ValueTypeArgumentConventionFactory>();
        services.TryAddSingleton<IValueTypeResultConventionFactory, ValueTypeResultConventionFactory>();
        services.TryAddSingleton<IValueTypeReturnConventionFactory, ValueTypeReturnConventionFactory>();
        services.TryAddSingleton<IStructConventionCallClassifier, StructConventionCallClassifier>();
        services.TryAddSingleton<IStructResultCallClassifier, StructResultCallClassifier>();
        services.TryAddSingleton<Methods.IInstanceFieldPlaceReader, Methods.InstanceFieldPlaceReader>();
        services.TryAddSingleton<IFieldArgumentLayoutReader, FieldArgumentLayoutReader>();
        services.TryAddSingleton<IForwardedCallFinder, ForwardedCallFinder>();
        services.TryAddSingleton<IReturnedArgumentFinder, ReturnedArgumentFinder>();
        services.TryAddSingleton<IStoringInstructionFinder, StoringInstructionFinder>();
        services.TryAddSingleton<IParameterFieldChainReader, ParameterFieldChainReader>();
        services.TryAddSingleton<IFieldArgumentUseReader, FieldArgumentUseReader>();
        services.TryAddSingleton<IFieldArgumentUseScanner, FieldArgumentUseScanner>();
        services.TryAddSingleton<IFieldArgumentPlanner, FieldArgumentPlanner>();
        services.AddStructLanes();
        return services;
    }
}
