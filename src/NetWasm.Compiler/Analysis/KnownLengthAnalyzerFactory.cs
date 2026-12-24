// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis;

internal static class KnownLengthAnalyzerFactory
{
    public static IKnownLengthAnalyzer Create(ITypedStackValidator stacks, ICalledMethodResolver calledMethods) =>
        new KnownLengthAnalyzer(stacks, new ReachingStores(StoredSlots.Locals), new AddressTakenLocalFinder(),
            new StringLengthCallClassifier(calledMethods));
}
