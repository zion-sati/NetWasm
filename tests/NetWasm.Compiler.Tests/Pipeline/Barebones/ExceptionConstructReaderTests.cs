// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class ExceptionConstructReaderTests
{
    private static readonly CilInstruction Return = new(3, 4, CilOperation.Return, new CilOperand.None());

    private readonly ExceptionConstructReader _reader = new();

    // A rewrite's instruction stands for the one it was made from.
    [Theory]
    [InlineData(CilOperation.Throw, true)]
    [InlineData(CilOperation.Rethrow, true)]
    [InlineData(CilOperation.Nop, false)]
    public void AThrowIsReadAtItsOwnOffset(CilOperation operation, bool read)
    {
        var body = Body(new CilInstruction(0, 1, operation, new CilOperand.None()) { OriginalOffset = 0x20 });

        Assert.Equal(read ? [new(0x20, "throw")] : Array.Empty<BarebonesConstruct>(), _reader.Read(body, null!, EmissionFixtures.Options));
    }

    // A filter's own code comes before its handler, which is where the catch is written.
    [Theory]
    [InlineData(CilExceptionRegionKind.Catch, "catch")]
    [InlineData(CilExceptionRegionKind.Filter, "catch with a when filter")]
    [InlineData(CilExceptionRegionKind.Finally, "finally (of a try, using, lock or foreach)")]
    [InlineData(CilExceptionRegionKind.Fault, "finally in an iterator")]
    public void AProtectedBlockIsReadAtItsHandler(CilExceptionRegionKind kind, string description)
    {
        var body = Body(new CilInstruction(2, 3, CilOperation.Nop, new CilOperand.None()) { OriginalOffset = 0x12 }) with
        {
            ExceptionRegions = [new(kind, 0, 1, 2, 1, null, kind == CilExceptionRegionKind.Filter ? 1 : null)],
        };

        Assert.Equal([new(0x12, description)], _reader.Read(body, null!, EmissionFixtures.Options));
    }

    [Fact]
    public void AnUnknownBlockAndAMissingBodyAreRefused()
    {
        var body = Body() with { ExceptionRegions = [new((CilExceptionRegionKind)99, 0, 1, 3, 1, null, null)] };

        Assert.Throws<ArgumentOutOfRangeException>(() => _reader.Read(body, null!, EmissionFixtures.Options).ToArray());
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, null!, EmissionFixtures.Options));
    }

    private static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(ValidationTestData.Method(), 1, [], [.. instructions, Return]);
}
