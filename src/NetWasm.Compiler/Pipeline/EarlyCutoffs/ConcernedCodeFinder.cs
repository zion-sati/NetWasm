// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Cases for the answers of a virtual method concern a type that answers it, a list one that belongs in it.
internal sealed class ConcernedCodeFinder(IRemovedTypeFinderFactory removed, IHeldDeclarationReader declarations, IHeldMethodReader held,
    INullableTypeResolver nullables, IEnumerable<IListedTypeRule> lists) : IConcernedCodeFinder
{
    private readonly IRemovedTypeFinderFactory _removed = removed ?? throw new ArgumentNullException(nameof(removed));
    private readonly IHeldDeclarationReader _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
    private readonly IHeldMethodReader _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly INullableTypeResolver _nullables = nullables ?? throw new ArgumentNullException(nameof(nullables));
    private readonly ImmutableDictionary<UnitTypeCaseReason, IListedTypeRule> _lists =
        (lists ?? throw new ArgumentNullException(nameof(lists))).ToImmutableDictionary(static rule => rule.Reason);

    public CutoffFinding<ConcernedCode> Find(ImmutableArray<UnitTypeCases> cases, IReadOnlyCollection<CliTypeIdentity> added, ChangedOverrides overrides, IAnsweredDeclarationFinder answered,
        EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(added);
        ArgumentNullException.ThrowIfNull(overrides);
        ArgumentNullException.ThrowIfNull(answered);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        if (added.Count == 0 && overrides.Receivers.IsEmpty) return new ConcernedCode([], [], [], []);
        var gone = _removed.Create(request);
        // One of another shape, and a generic type itself, is an obstacle to the edit (AddedTypeObstacleFinder).
        var listed = added.Where(static type => type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation && !type.ContainsGenericParameters)
            .Select(type => new ListedType(type, metadata.TypeDefinitions.ResolveTypeIdentity(type)))
            .Where(static type => type.Identity.Shape == CliTypeShape.GenericInstantiation || type.Definition!.GenericArity == 0).ToArray();
        // An enum is an obstacle to the edit too. A box of a nullable is one of the value in it. A struct that no code boxes yet has its cases all the same, for a later edit that does
        // finds the struct in the program.
        var receivers = listed.Where(type => type.Definition is { IsAbstract: false, IsByRefLike: false, IsEnum: false } && _nullables.Resolve(type.Identity) is null).Select(static type => type.Identity).ToArray();
        var declarations = new Dictionary<UnitTypeCases, MethodInstanceModel>();
        foreach (var held in cases.Where(held => held.Declaration is { } declaration && !IsTaken(declaration, gone, request.Metadata)))
        {
            if (!_declarations.Read(held.Declaration!, gone, request.Metadata, metadata).Holds(out var declaration, out var unread)) return Blocked(unread);
            declarations.Add(held, declaration);
        }
        ImmutableArray<AnsweredDeclaration> answers = [.. answered.Find(declarations.Values, receivers),
            .. answered.Find([.. declarations.Values.Where(declaration => overrides.Names.Contains(declaration.Definition.Name))], overrides.Receivers)];
        var names = answers.Select(static answer => answer.Declaration.CanonicalName).ToHashSet(StringComparer.Ordinal);
        var concerned = cases.Where(held => held.Declaration is not null
            ? declarations.TryGetValue(held, out var declaration) && names.Contains(declaration.CanonicalName)
            : listed.Any(type => _lists[held.Reason].Lists(type, metadata))).ToArray();
        var obstacle = concerned.Where(static held => held.Declaration is null).Select(held => _lists[held.Reason].Obstacle).FirstOrDefault(static found => found is not null);
        if (obstacle is not null) return Blocked(obstacle);
        // The compiler writes a struct's comparison in the code that calls it (InlineDispatchCallerFinder), and not in a function that calls share.
        var shared = concerned.Where(static held => held.Reason == UnitTypeCaseReason.SharedVirtualCall).Select(held => declarations[held]).ToArray();
        var sharing = shared.Select(static declaration => declaration.CanonicalName).ToHashSet(StringComparer.Ordinal);
        if (answers.Where(answer => sharing.Contains(answer.Declaration.CanonicalName)).SelectMany(static answer => answer.Targets)
            .FirstOrDefault(target => metadata.Intrinsics.TryGetIntrinsic(target.Method.Definition.Key, out _)) is { } inPlace)
        {
            return Blocked($"{inPlace.Method.CanonicalName} answers for {inPlace.ReceiverType}, and the program's calls share a function that has no place for it");
        }

        var methods = ImmutableArray.CreateBuilder<WrittenMethod>();
        foreach (var method in concerned.SelectMany(static held => held.Methods).DistinctBy(static method => (method.Definition, Convert.ToHexString(method.Encoding))))
        {
            // One that is no instantiation is its definition.
            if (method.Encoding.Length == 0) methods.Add(new(method.Definition));
            else if (_held.Read(method, gone, request.Metadata, metadata).Holds(out var instance, out var unread)) methods.Add(new(method.Definition, instance));
            else return Blocked(unread);
        }
        return new ConcernedCode(methods.ToImmutable(), [.. shared], answers, [.. receivers]);
    }

    // No code calls a virtual method that an edit took from its class.
    private static bool IsTaken(UnitDeclaration declaration, IRemovedTypeFinder gone, MetadataCompilationSnapshot program) => gone.Find(declaration.DeclaringType) is null &&
        !program.Assemblies.Any(assembly => assembly.Identity == declaration.Definition.Assembly && assembly.Methods.ContainsKey(declaration.Definition.MetadataToken));

    private static CutoffFinding<ConcernedCode> Blocked(string obstacle) => CutoffFinding<ConcernedCode>.Blocked(obstacle);
}
