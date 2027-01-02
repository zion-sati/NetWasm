// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.Inputs.Definitions;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

namespace NetWasm.Compiler.Metadata.Inputs;

public static class CompilationInputReaderFactory
{
    public static ICompilationInputReader Create()
    {
        var signatures = new SignatureContentWriter();
        var names = new DefinitionNameReader();
        var extensions = new ExtensionMarkFinder();
        return new CompilationInputReader(StateMachineFinderFactory.CreateKickoffs(), StateMachineFinderFactory.CreateIteratorMembers(),
            new AssemblyEntityFingerprinterFactory(new EntityFingerprinterFactory(signatures)),
            new AssemblyShapeFingerprinter(signatures, new ModuleShapeFingerprinter(extensions), extensions, new DefinitionEnumerator(), names,
                new DefinitionShapeFingerprinter(new ValueTypeBaseChecker(), extensions)),
            new MethodBodyContentWriter(signatures, new IlContentWriter()),
            new KeptDefinitionReader(ImageDefinitionReaderFactory.CreateOwners(), ImageDefinitionReaderFactory.Create(), names,
                new ObjectFieldFingerprinter()));
    }
}
