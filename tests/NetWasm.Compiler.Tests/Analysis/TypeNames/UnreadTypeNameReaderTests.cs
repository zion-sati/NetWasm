// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeNames;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static ClosedTypeShapes;

public sealed class UnreadTypeNameReaderTests
{
    [Fact]
    public void KnowsNoName() => Assert.Null(new UnreadTypeNameReader().Read(TypeNameKind.Name, Type(isValueType: true)));
}
