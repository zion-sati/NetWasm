// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Attributes;

internal interface IAttributeQueryPhraser
{
    // The reference as a person reads it: the call, its target and filter where the compile knows them.
    string Phrase(AttributeQueryReference reference);
}
