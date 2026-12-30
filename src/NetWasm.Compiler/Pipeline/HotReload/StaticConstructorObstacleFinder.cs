// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A constructor may not have run when a later edit changes it, so each edit that does so is looked at, whichever way it is compiled.
// That of a class which holds the C# compiler's lambdas only makes the object they share.
internal sealed class StaticConstructorObstacleFinder(
    IAddedDefinitionReader definitions,
    ILambdaClassClassifier lambdas,
    IInitialValueCodeReaderFactory code,
    IInitialValueObstacleFinder initialValues) : IStaticConstructorObstacleFinder
{
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ILambdaClassClassifier _lambdas = lambdas ?? throw new ArgumentNullException(nameof(lambdas));
    private readonly IInitialValueCodeReaderFactory _code = code ?? throw new ArgumentNullException(nameof(code));
    private readonly IInitialValueObstacleFinder _initialValues = initialValues ?? throw new ArgumentNullException(nameof(initialValues));

    public string? Find(EarlyCutoffRequest request, ImmutableArray<GivenStaticConstructor> given, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var written = request.Inputs.Changes.Assemblies.SelectMany(static assembly => assembly.ChangedBodies.Concat(assembly.Added)
            .Select(token => new EntityKey(new(assembly.Name), token))).ToHashSet();
        var changed = given.Where(constructor => written.Contains(constructor.Constructor) && !IsOfLambdas(constructor)).ToArray();
        if (changed.Length == 0) return null;
        var added = _definitions.Read(request.Inputs.Changes, HandleKind.FieldDefinition);
        var app = request.Options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal);
        var code = _code.Create(request.Metadata, metadata);
        return changed.Select(constructor =>
        {
            var method = metadata.Methods.GetMethod(constructor.Constructor);
            return _initialValues.Find(code.Read(method), new(method.DeclaringType, New(method, constructor, added, metadata), app, metadata));
        }).FirstOrDefault(static obstacle => obstacle is not null);

        bool IsOfLambdas(GivenStaticConstructor constructor) =>
            _lambdas.IsLambdaClass(metadata.Types.GetTypeDefinition(metadata.Methods.GetMethod(constructor.Constructor).DeclaringType).Name);
    }

    private static HashSet<EntityKey> New(MethodDefinitionModel constructor, GivenStaticConstructor given, IEnumerable<EntityKey> added, ProgramMetadataServices metadata) =>
        [.. metadata.Types.GetTypeDefinition(constructor.DeclaringType).Fields.Except(given.Fields), .. added];
}
