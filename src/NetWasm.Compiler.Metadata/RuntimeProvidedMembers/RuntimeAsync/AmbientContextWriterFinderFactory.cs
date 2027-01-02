// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Compiler.Metadata.TypeReach;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// Composes the finder with the walk over the types a program names.
internal static class AmbientContextWriterFinderFactory
{
    internal static IAmbientContextWriterFinder Create()
    {
        var entities = new TypeEntityReader(new RawCilInstructionReader(new RawCilBranchTargetReader()));
        var names = new NamedTypeReader(new TypeDefinitionNameReader(), new TypeReferenceIdentityReader());
        return new AmbientContextWriterFinder(entities, new TypeReachChecker(new TypeNamerReader(entities, names), names));
    }
}
