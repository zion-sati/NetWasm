// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

// A patch gives such a field storage, and a full compile lays out only the fields its program has.
// A field of an instantiation the program lacks sends the edit to a full analysis before this one is asked (AppendableStaticFieldReader).
internal sealed class UnkeptFieldFinder : IUnkeptFieldFinder
{
    public EntityKey? Find(ReachableProgram program, EditedMethods analyzed)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(analyzed);
        return analyzed.Methods.SelectMany(static method => method.Instructions.Entities).Select(static named => (EntityKey?)named.Entity)
            .FirstOrDefault(entity => MetadataTokens.EntityHandle(entity!.Value.MetadataToken).Kind == HandleKind.FieldDefinition &&
                !program.Fields.Contains(entity.Value));
    }
}
