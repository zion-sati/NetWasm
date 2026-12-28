// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An edit may take away the method or a type it is made for. A definition of another form never comes here (EarlyCutoffPreconditions).
internal sealed class HeldDeclarationReader : IHeldDeclarationReader
{
    public CutoffFinding<MethodInstanceModel> Read(UnitDeclaration held, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        if (!program.Assemblies.Any(assembly => assembly.Identity == held.Definition.Assembly && assembly.Methods.ContainsKey(held.Definition.MetadataToken)))
            return CutoffFinding<MethodInstanceModel>.Blocked("a method that has a case for each type is gone");
        return held.MethodArguments.Prepend(held.DeclaringType).Select(removed.Find).FirstOrDefault(static found => found is not null) is { } gone
            ? CutoffFinding<MethodInstanceModel>.Blocked($"{gone} is gone")
            : new MethodInstanceModel(metadata.Methods.GetMethod(held.Definition), held.DeclaringType, held.MethodArguments, held.Signature);
    }
}
