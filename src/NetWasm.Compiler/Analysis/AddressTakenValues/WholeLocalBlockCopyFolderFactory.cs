// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal static class WholeLocalBlockCopyFolderFactory
{
    public static WholeLocalBlockCopyFolder Create(
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ICalledMethodResolver calledMethods,
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields,
        bool enabled)
    {
        var temporaries = new TemporaryResolver();
        return new(
            graphs,
            stacks,
            new SlotAccessCounter(),
            new CopyOperandReader(
                new CopyAddressResolver(new UnsafeViewClassifier(calledMethods), temporaries),
                new CopyLengthResolver(calledMethods, temporaries)),
            new CopyCoverageChecker(typeDefinitions, fields),
            new DeadCopyPropagator(new SlotAccessCounter(), new NonFallthroughEntryFinder()),
            enabled);
    }
}
