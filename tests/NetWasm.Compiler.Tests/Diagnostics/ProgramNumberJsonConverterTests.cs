// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.Json;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Diagnostics;
using Xunit;

namespace NetWasm.Compiler.Tests.Diagnostics;

public sealed class ProgramNumberJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new ProgramNumberJsonConverter() } };

    [Fact]
    public void ANumberIsWrittenAsANumber() =>
        Assert.Equal("[17,0]", JsonSerializer.Serialize(
            new ProgramNumber[] { new(ProgramNumberKind.Type, 17), new(ProgramNumberKind.LastSubtype, 0) }, Options));

    [Fact]
    public void NoneIsRead() =>
        Assert.Throws<NotSupportedException>(() => JsonSerializer.Deserialize<ProgramNumber>("17", Options));

    [Fact]
    public void RejectsAMissingWriter() =>
        Assert.Throws<ArgumentNullException>(() => new ProgramNumberJsonConverter().Write(null!, default, Options));
}
