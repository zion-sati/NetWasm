// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal interface IReferenceTypeFactReader
{
    // What is known of the class of the object on top of the stack where the instruction at the index starts, which must
    // read a reference; null where nothing is.
    TypeFact? Read(TypeFactBody body, int consumer);

    // The same of the value `depth` places below the top, as a call's earlier arguments are.
    TypeFact? Read(TypeFactBody body, int consumer, int depth);
}
