// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class ChangedOverrideReader(IChangedVirtualMethodReader methods, IMetadataEntityBaseTypeResolverFactory bases) : IChangedOverrideReader
{
    private readonly IChangedVirtualMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMetadataEntityBaseTypeResolverFactory _bases = bases ?? throw new ArgumentNullException(nameof(bases));

    public CutoffFinding<ChangedOverrides> Read(EditedProgram program, EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        var changed = _methods.Read(request, metadata);
        if (changed.Length == 0) return ChangedOverrides.None;
        var owners = changed.Select(static method => method.Owner).ToHashSet();
        var resolver = _bases.Create(request.Metadata);
        var answers = new Dictionary<EntityKey, bool>();
        var receivers = program.AllocatedTypes.Where(static type => type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation)
            .Select(type => (Type: type, Definition: metadata.TypeDefinitions.ResolveTypeIdentity(type))).Where(type => IsOne(type.Definition.Key)).ToArray();
        // A call on a type parameter names the method that answers if the parameter is a sealed class (ConstrainedCallSiteReader).
        var isNamed = receivers.Where(static type => type.Definition.IsSealed).Select(static type => type.Type.CanonicalName).ToArray();
        return isNamed.FirstOrDefault(name => kept.Plans.Program.ConstructedMethods.Any(method => method.Contains(name, StringComparison.Ordinal))) is { } direct
            ? CutoffFinding<ChangedOverrides>.Blocked($"generic code may call an override of the sealed {direct} directly")
            : new ChangedOverrides(changed.Select(static method => method.Name).ToHashSet(StringComparer.Ordinal), [.. receivers.Select(static type => type.Type)]);

        bool IsOne(EntityKey type)
        {
            if (owners.Contains(type)) return true;
            if (!answers.TryGetValue(type, out var isOne)) answers.Add(type, isOne = resolver.GetBaseType(type) is { } parent && IsOne(parent));
            return isOne;
        }
    }
}
