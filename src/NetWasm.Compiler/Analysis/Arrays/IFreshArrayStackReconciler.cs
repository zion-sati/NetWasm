// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IFreshArrayStackReconciler
{
    // Brings the slots to the depth of an instruction's entry stack: after an instruction whose effect was not known,
    // all but the top of the entry stack lay below its operands, untouched; a block entered with values on the stack
    // knows nothing of them.
    void Reconcile(List<FreshArrayFact> slots, int depth, bool afterUnknownEffect);
}
