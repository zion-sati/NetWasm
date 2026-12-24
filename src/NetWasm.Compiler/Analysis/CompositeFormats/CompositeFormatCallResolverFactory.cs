// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats;

internal static class CompositeFormatCallResolverFactory
{
    internal static CompositeFormatCallResolver Create(
        ICalledMethodResolver calledMethods,
        ICalleeMethodBodyReader calleeBodies,
        ISwitchDecidedBranchPruner switchDecided) =>
        new(calledMethods, calleeBodies, switchDecided, new FormatShapeReader(), new KeyJoinRecognizer(),
            new FormatForwardReader(calledMethods));
}
