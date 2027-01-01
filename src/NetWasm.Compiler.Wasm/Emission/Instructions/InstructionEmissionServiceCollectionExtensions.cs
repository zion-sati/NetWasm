// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Instructions.NativeIntegers;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Exceptions;
using NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Wasm.Emission.Instructions;

internal static class InstructionEmissionServiceCollectionExtensions
{
    public static IServiceCollection AddWasmInstructionEmission(
        this IServiceCollection services)
    {
        services.AddSingleton<INativeIntegerConversionEmitter,
            NativeIntegerConversionEmitter>();
        services.AddSingleton<INumberConversionEmitter, NumberConversionEmitter>();
        services.AddWasmMemoryInstructions();
        services.AddWasmObjectInstructions();

        services.AddSingleton<ISolePredecessorResolver, SolePredecessorResolver>();
        services.AddSingleton<ICilTypeIdentityResolver, CilTypeIdentityResolver>();
        services.AddSingleton<ICilTypeOperandResolver, CilTypeOperandResolver>();
        services.AddSingleton<IArgumentTypeResolver, ArgumentTypeResolver>();
        services.AddSingleton<IArgumentSignatureTypeResolver,
            ArgumentSignatureTypeResolver>();
        services.AddSingleton<BulkValueCopyEmitter>();
        services.AddSingleton<IValueCopyEmitter>(provider =>
            new SmallValueCopyEmitter(provider.GetRequiredService<BulkValueCopyEmitter>()));
        services.AddSingleton<IImplicitExceptionEmitter, ImplicitExceptionEmitter>();
        services.AddSingleton<IReceiverNullProver, ReceiverNullProver>();
        services.AddSingleton<IRuledOutExceptionReader, RuledOutExceptionReader>();
        services.AddSingleton<IProofVerificationRequestFactory, ProofVerificationRequestFactory>();
        services.AddSingleton<IRectangularArrayFailureEmitter, RectangularArrayFailureEmitter>();
        services.AddSingleton<IExceptionPayloadBlockEmitter,
            ExceptionPayloadBlockEmitter>();
        services.TryAddSingleton<ITypeNamesakeResolver, TypeNamesakeResolver>();
        services.AddSingleton<IProgramCoreLibraryTypeFinder, ProgramCoreLibraryTypeFinder>();
        services.AddSingleton<IExceptionFieldLayoutResolver,
            ExceptionFieldLayoutResolver>();
        services.AddSingleton<IExceptionObjectStateReader, ExceptionObjectStateReader>();
        services.AddSingleton<IManagedTerminalExceptionBoundaryEmitter,
            ManagedTerminalExceptionBoundaryEmitter>();
        services.AddSingleton<IManagedTerminalTrapBoundaryEmitter,
            ManagedTerminalTrapBoundaryEmitter>();
        services.AddSingleton<IUnhandledExceptionBoundaryEmitter, UnhandledExceptionBoundaryEmitter>();
        services.AddSingleton<IInstructionCommandFactory,
            InstructionCommandFactory>();
        services.AddSingleton<ICheckedBinaryEmitter, CheckedBinaryEmitter>();
        services.AddSingleton<IFloatingRemainderEmitter, FloatingRemainderEmitter>();
        services.AddSingleton<ConstantsStackEmitter>();
        services.AddSingleton<LocalsArgumentsEmitter>();
        services.AddSingleton<ExceptionAndReturnEmitter>();
        services.AddSingleton<IThrowEmitter, RuntimeThrowEmitter>();
        services.AddSingleton<StructuredControlFlowInstructionHandler>();
        services.AddSingleton<InstructionPrefixEmitter>();
        services.AddSingleton<NumericOperatorEmitter>();
        services.AddSingleton<NumericConversionInstructionEmitter>();
        services.AddSingleton<NumericComparisonInstructionEmitter>();
        services.AddSingleton<ExceptionalNumericInstructionEmitter>();
        services.AddSingleton<ConditionalSelectEmitter>();
        services.AddSingleton<Runtime.SimdVectors.ConstantVectorEmitter>();
        services.AddSingleton<NumericInstructionEmitter>();
        services.AddInstructionCommandProvider<ConstantsStackEmitter>();
        services.AddInstructionCommandProvider<LocalsArgumentsEmitter>();
        services.AddInstructionCommandProvider<ExceptionAndReturnEmitter>();
        services.AddInstructionCommandProvider<StructuredControlFlowInstructionHandler>();
        services.AddInstructionCommandProvider<InstructionPrefixEmitter>();
        services.AddInstructionCommandProvider<NumericInstructionEmitter>();

        services.AddSingleton<IInstructionDispatcherFactory,
            InstructionDispatcherFactory>();
        services.AddSingleton<IStackStorageAnchorValueEmitter, StackStorageAnchorValueEmitter>();
        services.AddSingleton<IStackStorageAnchorEmitter, StackStorageAnchorEmitter>();
        services.AddSingleton<ICilInstructionDispatcher>(provider =>
            provider.GetRequiredService<IInstructionDispatcherFactory>().Create());
        return services;
    }

}
