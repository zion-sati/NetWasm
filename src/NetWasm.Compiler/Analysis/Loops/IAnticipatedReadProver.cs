// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IAnticipatedReadProver
{
    // Whether the instructions from start run first in the progress's region, the loop's test or its body: after the
    // region's start with no landing between, after nothing that can throw or run code but the runs already moved ahead
    // of the loop, and in the same protected blocks as the entry jump. In the test that is first on every entry; in the
    // body, first in every iteration, so on entry once the test passes. A store to a slot before them is fine only
    // outside every block, where a throw leaves the method and nothing sees the slot. The progress carries what earlier
    // calls read, so the region is read once.
    bool Proves(MethodBranchLayout layout, RoslynLoop loop, int start, AnticipationProgress progress);
}
