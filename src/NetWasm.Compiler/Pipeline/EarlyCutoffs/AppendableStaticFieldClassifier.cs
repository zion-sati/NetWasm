// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A field with data of the assembly's behind it needs that too, each instantiation of a generic type has its own, and the
// first access to a type may bring the program its static constructor.
internal sealed class AppendableStaticFieldClassifier : IAppendableStaticFieldClassifier
{
    public bool IsAppendable(FieldDefinitionModel field, UnitProgramFacts program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        return field is { IsStatic: true, InitialData.IsDefaultOrEmpty: true } &&
            metadata.Types.GetTypeDefinition(field.DeclaringType) is { GenericArity: 0 } owner &&
            (owner.FindStaticConstructor(metadata.Methods) is not { } constructor || program.DirectMethods.ContainsKey(constructor));
    }
}
