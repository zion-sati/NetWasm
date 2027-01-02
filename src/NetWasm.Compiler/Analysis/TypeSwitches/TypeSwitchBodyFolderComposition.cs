// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

/// <summary>Composes the folder of comparisons with typeof, for the program and for a method analyzed alone.</summary>
internal static class TypeSwitchBodyFolderComposition
{
    public static ITypeSwitchBodyFolder Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks) => new TypeSwitchBodyFolder(graphs, stacks,
        new TypeComparisonRewriter(new TypeComparisonBranchDecider()), new BodyProofCarrier(), new UnreachableCodeEraser(new UnreachableInstructionEraser()));
}
