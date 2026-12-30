// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Cases for the answers of a virtual method concern a type that answers it, a list one that belongs in it.
internal sealed class ConcernedCodeFinder(IRemovedTypeFinderFactory removed, IHeldDeclarationReader declarations, IHeldMethodReader held,
    IEnumerable<IListedTypeRule> lists) : IConcernedCodeFinder
{
    private readonly IRemovedTypeFinderFactory _removed = removed ?? throw new ArgumentNullException(nameof(removed));
    private readonly IHeldDeclarationReader _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
    private readonly IHeldMethodReader _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly ImmutableDictionary<UnitTypeCaseReason, IListedTypeRule> _lists =
        (lists ?? throw new ArgumentNullException(nameof(lists))).ToImmutableDictionary(static rule => rule.Reason);

    public CutoffFinding<ConcernedCode> Find(ImmutableArray<UnitTypeCases> cases, IReadOnlyCollection<CliTypeIdentity> added, IAnsweredDeclarationFinder answered,
        EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(added);
        ArgumentNullException.ThrowIfNull(answered);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        if (added.Count == 0) return new ConcernedCode([], [], [], []);
        var gone = _removed.Create(request);
        // One of another shape, and an open generic type, is an obstacle to the edit (AddedTypeObstacleFinder).
        var listed = added.Where(static type => type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation)
            .Select(type => new ListedType(type, metadata.TypeDefinitions.ResolveTypeIdentity(type))).ToArray();
        // An edit that makes an object of a struct it adds is compiled whole (AddedStructObstacleFinder).
        var receivers = listed.Where(static type => type.Definition is { IsAbstract: false, IsValueType: false }).Select(static type => type.Identity).ToArray();
        var declarations = new Dictionary<UnitTypeCases, MethodInstanceModel>();
        foreach (var held in cases.Where(static held => held.Declaration is not null))
        {
            if (!_declarations.Read(held.Declaration!, gone, request.Metadata, metadata).Holds(out var declaration, out var unread)) return Blocked(unread);
            declarations.Add(held, declaration);
        }
        var answers = answered.Find(declarations.Values, receivers);
        var names = answers.Select(static answer => answer.Declaration.CanonicalName).ToHashSet(StringComparer.Ordinal);
        var concerned = cases.Where(held => declarations.TryGetValue(held, out var declaration)
            ? names.Contains(declaration.CanonicalName)
            : listed.Any(type => _lists[held.Reason].Lists(type, metadata))).ToArray();
        var obstacle = concerned.Where(static held => held.Declaration is null).Select(held => _lists[held.Reason].Obstacle).FirstOrDefault(static found => found is not null);
        if (obstacle is not null) return Blocked(obstacle);
        var methods = ImmutableArray.CreateBuilder<WrittenMethod>();
        foreach (var method in concerned.SelectMany(static held => held.Methods).DistinctBy(static method => (method.Definition, Convert.ToHexString(method.Encoding))))
        {
            // One that is no instantiation is its definition.
            if (method.Encoding.Length == 0) methods.Add(new(method.Definition));
            else if (_held.Read(method, gone, request.Metadata, metadata).Holds(out var instance, out var unread)) methods.Add(new(method.Definition, instance));
            else return Blocked(unread);
        }
        return new ConcernedCode(methods.ToImmutable(), [.. concerned.Where(static held => held.Reason == UnitTypeCaseReason.SharedVirtualCall).Select(held => declarations[held])], answers, [.. receivers]);
    }

    private static CutoffFinding<ConcernedCode> Blocked(string obstacle) => CutoffFinding<ConcernedCode>.Blocked(obstacle);
}
