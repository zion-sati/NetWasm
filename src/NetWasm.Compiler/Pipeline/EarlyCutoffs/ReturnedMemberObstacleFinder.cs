// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A member that an edit took away and a later one brings back has its number still, so it is no added definition. The program may
// have been compiled without it: then it is no export, and its enum's names lack it. A lookup of its name is
// LookedUpMemberObstacleFinder's. A static constructor has run, or not, for the fields its class had before; the one that is back has
// not. That of the class which holds the C# compiler's lambdas only makes the object they share, and the program has that one still.
// The rest of what can reach a member without code that names it is in its type's shape.
internal sealed class ReturnedMemberObstacleFinder(ILambdaClassClassifier lambdas) : IAddedDefinitionObstacleFinder
{
    private readonly ILambdaClassClassifier _lambdas = lambdas ?? throw new ArgumentNullException(nameof(lambdas));

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var methods = Returned(HandleKind.MethodDefinition).Select(metadata.Methods.GetMethod).ToArray();
        if (methods.FirstOrDefault(static method => method.IsCalledByHost) is { } entered)
            return $"{metadata.Symbols.Format(entered)} is back, and a host can call it";
        if (methods.FirstOrDefault(method => method.Name == ".cctor" && !_lambdas.IsLambdaClass(metadata.Types.GetTypeDefinition(method.DeclaringType).Name)) is { } constructor)
            return $"{metadata.Symbols.Format(constructor)} is back, and has not run";
        return Returned(HandleKind.FieldDefinition).Select(metadata.Fields.GetField).FirstOrDefault(field => metadata.Types.GetTypeDefinition(field.DeclaringType).IsEnum) is { } shown
            ? $"{metadata.Symbols.Format(shown.DeclaringType)}.{shown.Name} is back, and the app may show its name"
            : null;

        ImmutableArray<EntityKey> Returned(HandleKind kind) => [.. request.Inputs.Changes.Assemblies.SelectMany(assembly => assembly.Returned
            .Where(token => MetadataTokens.EntityHandle(token).Kind == kind).Select(token => new EntityKey(new AssemblyIdentity(assembly.Name), token)))];
    }
}
