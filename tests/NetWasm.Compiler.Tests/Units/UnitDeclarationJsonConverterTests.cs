// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Units;

public sealed class UnitDeclarationJsonConverterTests
{
    [Fact]
    public void ADeclarationReadsBackAsItWas()
    {
        using var program = new LoadedFields(UnitDeclarationCodecTests.Source);
        var declaration = UnitDeclarationCodecTests.Declaration(program);

        UnitDeclarationCodecTests.AssertSame(declaration, JsonSerializer.Deserialize<UnitDeclaration>(JsonSerializer.Serialize(declaration)));
        Assert.Throws<ArgumentNullException>("writer", () => new UnitDeclarationJsonConverter().Write(null!, declaration, JsonSerializerOptions.Default));
    }
}
