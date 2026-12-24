// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

namespace NetWasm.Compiler.Metadata.Inputs;

public static class CompilationInputReaderFactory
{
    public static ICompilationInputReader Create()
    {
        var signatures = new SignatureContentWriter();
        return new CompilationInputReader(StateMachineFinderFactory.CreateKickoffs(), StateMachineFinderFactory.CreateIteratorMembers(),
            new EntityFingerprinterFactory(signatures), new AssemblyShapeFingerprinter(signatures),
            new MethodBodyContentWriter(signatures, new IlContentWriter()));
    }
}
