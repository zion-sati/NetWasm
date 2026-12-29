// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A file is kept only while a type of it is gone, so that edits and their undoing leave none. No virtual call finds the class of a
// lambda, which goes with most edits of one, so none is kept for it.
internal sealed class OlderImageKeeper(ILambdaClassClassifier lambdas, ILastAssemblyFileReader files) : IOlderImageKeeper
{
    private readonly ILambdaClassClassifier _lambdas = lambdas ?? throw new ArgumentNullException(nameof(lambdas));
    private readonly ILastAssemblyFileReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public ImmutableArray<OlderImage> Keep(CompilationInputs last, CompilationInputs current)
    {
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(current);
        var images = ImmutableArray.CreateBuilder<OlderImage>();
        foreach (var assembly in current.Assemblies)
        {
            var gone = GoneTypes(assembly.Detail);
            if (gone.Count == 0) continue;
            images.AddRange(last.OlderImages.Where(image => image.Assembly == assembly.Name)
                .Select(image => image with { Types = [.. image.Types.Where(gone.Contains)] }).Where(static image => !image.Types.IsEmpty));
            if (last.Find(assembly.Name) is not { } before) continue;
            gone.ExceptWith(GoneTypes(before.Detail));
            if (gone.Count != 0 && _files.Read(assembly.Name, before.Content) is { } bytes) images.Add(new(assembly.Name, before.Content, bytes, [.. gone.Order()]));
        }
        return images.ToImmutable();
    }

    private HashSet<int> GoneTypes(AssemblyInputDetail? detail) => (detail?.Definitions.Values ?? [])
        .Where(definition => definition.IsGone && (TableIndex)(definition.Token >> 24) == TableIndex.TypeDef && !_lambdas.IsLambdaClass(definition.Name))
        .Select(static definition => definition.Token).ToHashSet();
}
