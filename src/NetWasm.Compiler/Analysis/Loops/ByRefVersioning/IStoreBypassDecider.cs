// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface IStoreBypassDecider
{
    // Whether a branch from before a copy's store, or the store itself, reaches the code after it up to a read, so the read
    // could see the copy without the store having run in this iteration. A branch from later in the loop goes back only to
    // the head of a loop the loop holds; where that head lies after the store, the jump into that loop either comes from
    // before the store, and this finds it, or follows the store.
    bool Decide((int Target, int Source)[] branches, int store, int read);
}
