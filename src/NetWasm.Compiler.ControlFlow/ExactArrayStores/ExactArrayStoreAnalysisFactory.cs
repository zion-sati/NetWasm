// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

// The analysis composed of its actors.
public sealed class ExactArrayStoreAnalysisFactory : IExactArrayStoreAnalysisFactory
{
    public IExactArrayStoreAnalysis Create(ITypeDefinitionResolver typeDefinitions, IFieldRepository fields) =>
        new ExactArrayStoreAnalysis(new ExactArrayStateSolver(
            new InstructionSuccessorFinder(),
            new ExactSlotTransfer(new PushedSlotReader(fields, new ExactElementTypeProver(new SoleRuntimeTypeClassifier(typeDefinitions))))));
}
