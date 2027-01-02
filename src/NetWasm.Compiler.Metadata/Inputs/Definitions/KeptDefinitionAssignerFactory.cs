// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Assemblies.Types;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

public static class KeptDefinitionAssignerFactory
{
    public static IDefinitionAssigner Create(CompilationInputs last)
    {
        var names = new DefinitionNameReader();
        return new KeptDefinitionAssigner(last, ImageDefinitionReaderFactory.CreateOwners(), ImageDefinitionReaderFactory.Create(),
            new DefinitionRenamer(new GeneratedNameChooser(new GeneratedNameOrdinalRewriter(), names), names, new GenericDefinitionReader()),
            new BesideObjectFieldClassifier(new ValueTypeBaseChecker()));
    }
}
