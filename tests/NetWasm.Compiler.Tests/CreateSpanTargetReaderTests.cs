// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class CreateSpanTargetReaderTests
{
    private readonly ICreateSpanTargetReader _reader =
        Assert.IsAssignableFrom<ICreateSpanTargetReader>(new CreateSpanTargetReader());

    [Fact]
    public void ReadsTheSpanAndElementTypesOfCoreLibsPublicStaticCreateSpan()
    {
        var fixture = new CreateSpanFixture();

        var target = _reader.Read(fixture.Target);

        Assert.NotNull(target);
        Assert.Equal(fixture.Span, target.SpanType);
        Assert.Equal(fixture.Element, target.ElementType);
    }

    [Theory]
    [InlineData(CreateSpanFault.NullTarget)]
    [InlineData(CreateSpanFault.DeclaringAssembly)]
    [InlineData(CreateSpanFault.ProgramsOwnHelpers)]
    [InlineData(CreateSpanFault.DeclaringName)]
    [InlineData(CreateSpanFault.MethodName)]
    [InlineData(CreateSpanFault.Instance)]
    [InlineData(CreateSpanFault.NonPublic)]
    [InlineData(CreateSpanFault.Arity)]
    [InlineData(CreateSpanFault.MethodArguments)]
    [InlineData(CreateSpanFault.MultipleMethodArguments)]
    [InlineData(CreateSpanFault.OpenElement)]
    [InlineData(CreateSpanFault.ParameterCount)]
    [InlineData(CreateSpanFault.MultipleParameters)]
    [InlineData(CreateSpanFault.HandleAssembly)]
    [InlineData(CreateSpanFault.HandleName)]
    [InlineData(CreateSpanFault.ReturnShape)]
    [InlineData(CreateSpanFault.ReturnName)]
    [InlineData(CreateSpanFault.ReturnAssembly)]
    [InlineData(CreateSpanFault.ReturnElement)]
    [InlineData(CreateSpanFault.ReturnArguments)]
    [InlineData(CreateSpanFault.MultipleReturnArguments)]
    public void AnyMethodThatIsNotThatCreateSpanIsNone(CreateSpanFault fault)
    {
        var fixture = new CreateSpanFixture(fault);

        Assert.Null(_reader.Read(fault == CreateSpanFault.NullTarget ? null : fixture.Target));
    }
}
