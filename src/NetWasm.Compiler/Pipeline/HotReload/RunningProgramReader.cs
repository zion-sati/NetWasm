// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class RunningProgramReader(
    IProgramMetadataServicesFactory metadataServices,
    IReplacedFieldObstacleFinder replacedFields,
    IKeptCompilationReader keptCompilations,
    IGivenStaticConstructorReader givenConstructors,
    IStaticConstructorObstacleFinder staticConstructors,
    ITypeIdentityResolverFactory identities,
    IRunningTypeReader types,
    IRunningCallableReader callables,
    IRunningNumbersReader numbers,
    IStaticInitializerGuardRemover guards,
    ITypeSymbolIdReader typeNames) : IRunningProgramReader
{
    private readonly IProgramMetadataServicesFactory _metadataServices = metadataServices ?? throw new ArgumentNullException(nameof(metadataServices));
    private readonly IReplacedFieldObstacleFinder _replacedFields = replacedFields ?? throw new ArgumentNullException(nameof(replacedFields));
    private readonly IKeptCompilationReader _keptCompilations = keptCompilations ?? throw new ArgumentNullException(nameof(keptCompilations));
    private readonly IGivenStaticConstructorReader _givenConstructors = givenConstructors ?? throw new ArgumentNullException(nameof(givenConstructors));
    private readonly IStaticConstructorObstacleFinder _staticConstructors = staticConstructors ?? throw new ArgumentNullException(nameof(staticConstructors));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IRunningTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IRunningCallableReader _callables = callables ?? throw new ArgumentNullException(nameof(callables));
    private readonly IRunningNumbersReader _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly IStaticInitializerGuardRemover _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly ITypeSymbolIdReader _typeNames = typeNames ?? throw new ArgumentNullException(nameof(typeNames));

    public CutoffFinding<RunningProgram> Read(EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var changes = request.Inputs.Changes;
        if (request.Inputs.Previous.Assemblies.IsEmpty) return Blocked("no earlier compile");
        if (changes.Removed != 0) return Blocked("the app no longer has an assembly it had");
        if (changes.Assemblies.FirstOrDefault(static assembly => assembly.Change == AssemblyInputChange.Unknown) is { } replaced)
            return Blocked($"{replaced.Name} was replaced");
        if (changes.Assemblies.FirstOrDefault(static assembly => assembly.Change == AssemblyInputChange.ShapeChanged) is { } changed)
            return Blocked($"{changed.Name} changed a type or member it had, an attribute, a reference, a resource or its first module initializer");
        var metadata = _metadataServices.Create(request.Metadata, request.Preparation.OptimizationSettings.RelaxedSimd);
        if (_replacedFields.Find(request, metadata) is { } field) return Blocked(field);
        if (!_keptCompilations.Read(request, metadata.Methods, metadata.Fields).Holds(out var kept, out var unread)) return Blocked(unread);
        using var units = kept.Units;
        if (kept.Facts.PatchLedger is not { } ledger) return Blocked("the last compile left no room for edits");
        var given = _givenConstructors.Read(request.Inputs, ledger.StaticConstructors, metadata);
        if (_staticConstructors.Find(request, given, metadata) is { } initialized) return Blocked(initialized);
        var program = kept.Plans.Program;
        if (!_types.Read(program, request).Holds(out var allocated, out var gone) ||
            !_types.Read(program with { AllocatedTypes = program.RuntimeTypes }, request).Holds(out var named, out gone))
        {
            return Blocked(gone);
        }
        if (!_callables.Read(program with { CallableMethods = [.. program.CallableMethods, .. ledger.DelegateTargets] }, request, metadata).Holds(out var callables, out var uncallable)) return Blocked(uncallable);
        var numbers = _guards.Remove(_numbers.Read(kept, request.Metadata, _identities.Create(request.Metadata)), request.Inputs, metadata);
        return new RunningProgram(kept.Compile.Module, kept.Facts.IdOf(kept.Compile.Module), numbers, kept.Plans.Layouts, kept.Facts.SlottedFunctions)
        {
            RuntimeFeatures = kept.Facts.RuntimeFeatures,
            WholeModule = request.Options.HotReloadBase,
            BaseChanges = kept.Facts.BaseChanges,
            ModuleImports = kept.Facts.InteropManifest.ModuleImports,
            AllocatedTypes = [.. allocated],
            RuntimeTypes = [.. named],
            CallableMethods = [.. callables],
            StaticConstructors = given,
            NamedTypes = _typeNames.Read(kept.Facts.TypeSymbols),
        };
    }

    private static CutoffFinding<RunningProgram> Blocked(string obstacle) => CutoffFinding<RunningProgram>.Blocked(obstacle);
}
