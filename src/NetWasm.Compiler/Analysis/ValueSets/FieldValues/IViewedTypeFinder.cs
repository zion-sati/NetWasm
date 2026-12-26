// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

internal interface IViewedTypeFinder
{
    // The types whose fields code reaches as another type's, or through an offset address, with whether it is their static
    // ones: their stores do not show every value they hold.
    IReadOnlySet<(CliTypeIdentity Type, bool Statics)> Find(IReceiverFlowProgramView view);
}
