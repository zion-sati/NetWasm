// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Assemblies.Types;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal static class ImageDefinitionReaderFactory
{
    internal static IImageDefinitionReader Create()
    {
        var signatures = new SignatureContentWriter();
        var entities = new EntityFingerprinterFactory(signatures);
        var names = new GeneratedNameOrdinalRewriter();
        return new ImageDefinitionReader(new IdentityDefinitionNamerFactory(names, signatures, entities),
            new DefinitionIdentityReader(new DefinitionEnumerator(), new DefinitionShapeFingerprinter(new ValueTypeBaseChecker(), new ExtensionMarkFinder()), signatures, entities));
    }

    internal static IOrdinalOwnerFinderFactory CreateOwners() => new OrdinalOwnerFinderFactory(new MethodOrdinalReader(
        new RawCilInstructionReader(new RawCilBranchTargetReader()), new GeneratedNameOrdinalRewriter(), new GenericDefinitionReader()));
}
