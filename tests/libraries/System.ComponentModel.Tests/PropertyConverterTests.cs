// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.ComponentModel.Tests;

// The fixture returns 42 for 41 on desktop .NET 11 and on NetWasm.
public sealed class PropertyConverterTests
{
    [Test]
    public async Task ThePropertyTypeGivesTheConverterUnlessAnAttributeNamesOne() => await Assert.That(PropertyConverterFixture.EntryPoint.Run(41)).IsEqualTo(42);
}
