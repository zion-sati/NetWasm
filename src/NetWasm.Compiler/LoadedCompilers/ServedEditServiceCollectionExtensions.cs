// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.LoadedCompilers;

internal static class ServedEditServiceCollectionExtensions
{
    // A compiler that serves edits only, and looks before each file it keeps whether the project is its own. Before the compiler's
    // own services, which take the place of none that is there.
    public static IServiceCollection AddServedEdits(this IServiceCollection services, IProjectFilesGuard guard)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(guard);
        services.AddSingleton<IFullCompileAdmitter, RefusingFullCompileAdmitter>();
        services.AddSingleton<IUnitFileDeleter>(new GuardedUnitFileDeleter(new UnitFileDeleter(), guard));
        services.AddSingleton<IUnitFileWriter>(new GuardedUnitFileWriter(new UnitFileWriter(), guard));
        services.AddSingleton<IUnitFileRestamper>(new GuardedUnitFileRestamper(new UnitFileRestamper(), guard));
        services.AddSingleton<IUnitFolderCreator, AbsentUnitFolderCreator>();
        services.AddSingleton<IUnitInputsCommitter>(provider => new GuardedUnitInputsCommitter(
            new FileUnitInputsCommitter(provider.GetRequiredService<IUnitFileWriter>(), provider.GetRequiredService<IUnitFolderCreator>()), guard));
        services.AddSingleton(provider => new GuardedUnitKeptCompileCommitter(
            new FileUnitKeptCompileCommitter(provider.GetRequiredService<IUnitKeptCompileInvalidator>(),
                provider.GetRequiredService<IUnitFileWriter>(), provider.GetRequiredService<IUnitFileRestamper>(), provider.GetRequiredService<IUnitKeptPlanLoader>(), provider.GetRequiredService<IUnitFileDeleter>(), provider.GetRequiredService<IUnitFolderCreator>()), guard));
        services.AddSingleton<IUnitKeptCompileCommitter>(static provider => provider.GetRequiredService<GuardedUnitKeptCompileCommitter>());
        return services;
    }

    // A compiler that holds the inputs it keeps, and the assemblies it asked for.
    public static IServiceCollection AddHeldInputs(this IServiceCollection services, HeldCompileSlot slot, HeldAssemblies assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(assemblies);
        services.AddSingleton<CompilationInputCommitter>();
        return services.AddSingleton<ICompilationInputCommitter>(provider =>
            new HoldingAssemblyCommitter(new HoldingCompilationInputCommitter(provider.GetRequiredService<CompilationInputCommitter>(), slot.Inputs), slot, assemblies));
    }

    // A compiler that leaves the files kept for the next edit to do later.
    public static IServiceCollection AddWorkAfterAnswer(this IServiceCollection services, WorkAfterAnswer work)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(work);
        services.AddSingleton<ICompilationInputRecorder>(provider =>
            new DeferredCompilationInputRecorder(provider.GetRequiredService<CompilationInputRecorder>(), work));
        services.AddSingleton<IKeptCompileWriter>(provider => new DeferredKeptCompileWriter(provider.GetRequiredService<KeptCompileWriter>(), work));
        return services;
    }

    // A compiler that finds the last compile in memory, and leaves its own there for the next. After AddServedEdits, whose committer writes what this one completes.
    public static IServiceCollection AddHeldCompile(this IServiceCollection services, HeldCompile held, HeldCompileSlot slot)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(slot);
        services.AddSingleton<ServedPlans>();
        services.AddSingleton<ITypeRelationshipKeyCacheProvider, HeldTypeRelationshipKeyCacheProvider>();
        services.AddSingleton<ILastCompilationInputReader>(new HeldLastCompilationInputReader(held));
        services.AddSingleton<IUnitKeptCompileLoader>(new HeldUnitKeptCompileLoader(held));
        services.AddSingleton<IKeptFunctionIndexReader>(new HeldFunctionIndexReader(held));
        services.AddSingleton<IKeptPlanReader>(provider =>
            new HeldPlanReader(held, provider.GetRequiredService<ServedPlans>(), provider.GetRequiredService<IUnitKeptPlanLoader>(), new KeptPlanReader(provider.GetRequiredService<IRecordingDefinitionsFactory>())));
        services.AddSingleton<IUnitKeptCompileCommitter>(provider => new HoldingUnitKeptCompileCommitter(
            new HeldUnitKeptCompileCommitter(provider.GetRequiredService<GuardedUnitKeptCompileCommitter>(), held, provider.GetRequiredService<ServedPlans>(), slot),
            new CarriedFunctionIndexReader(slot, new KeptFunctionIndexReader()),
            slot));
        return services;
    }
}
