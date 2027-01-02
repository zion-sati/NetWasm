// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// A struct of four fields of one type, one after the other, and a span of that type after them where it has values.
internal sealed record StructLoopShape(string ElementType, bool HasValues)
{
    public string TypeName => (HasValues ? "View" : "Quad") + char.ToUpperInvariant(ElementType[0]) + ElementType[1..];
}
