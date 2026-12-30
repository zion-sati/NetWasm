// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

internal interface IAskedAnnotationReader
{
    // The nullability annotations an attribute query's answer has or would have, or null where its filter leaves them out.
    AskedMember? Read(AttributeQueryEntry query);
}
