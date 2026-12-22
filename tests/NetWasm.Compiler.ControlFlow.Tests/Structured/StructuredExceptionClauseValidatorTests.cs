// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredExceptionClauseValidatorTests
{
    private readonly StructuredExceptionClauseValidator _validator = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var method = Method();

        Assert.Throws<ArgumentNullException>(() => _validator.Validate(null!, method));
        Assert.Throws<ArgumentNullException>(() => _validator.Validate(Catch(method), null!));
    }

    [Fact]
    public void ConsistentCatchFinallyFaultAndFilterClausesAreAccepted()
    {
        var method = Method();

        _validator.Validate(Catch(method), method);
        _validator.Validate(Catch(method) with { CatchType = null, CatchTypeIdentity = CliTypeIdentity.FromStackKind(CliValueKind.I4) }, method);
        _validator.Validate(Finally(method), method);
        _validator.Validate(Finally(method) with { Kind = CilExceptionRegionKind.Fault }, method);
        _validator.Validate(Filter(method), method);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    [InlineData(0, -1)]
    public void AnInvalidHandlerSourceRangeIsRejected(int offset, int length)
    {
        var method = Method();

        var failure = Assert.Throws<InvalidOperationException>(() =>
            _validator.Validate(Catch(method) with { HandlerOffset = offset, HandlerLength = length }, method));

        Assert.Contains("invalid handler source range", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACatchClauseWithNoCatchTypeIsRejected()
    {
        var method = Method();

        var failure = Assert.Throws<InvalidOperationException>(() =>
            _validator.Validate(Catch(method) with { CatchType = null }, method));

        Assert.Contains("catch clause has no catch type", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANonCatchClauseWithACatchTypeIsRejected(bool identity)
    {
        var method = Method();
        var clause = identity
            ? Finally(method) with { CatchTypeIdentity = CliTypeIdentity.FromStackKind(CliValueKind.I4) }
            : Finally(method) with { CatchType = new EntityKey(new AssemblyIdentity("Fixture"), 0x02000001) };

        var failure = Assert.Throws<InvalidOperationException>(() => _validator.Validate(clause, method));

        Assert.Contains("non-catch clause carries a catch type", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandlerBlockThatIsUnknownOrStartsElsewhereIsRejected(bool unknown)
    {
        var method = Method();
        var clause = unknown
            ? Catch(method) with { HandlerBlock = new(9) }
            : Catch(method) with { HandlerOffset = 3 };

        var failure = Assert.Throws<InvalidOperationException>(() => _validator.Validate(clause, method));

        Assert.Contains("inconsistent handler block", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AFilterClauseWithoutAConsistentFilterIsRejected(int missing)
    {
        var method = Method();
        var clause = missing switch
        {
            0 => Filter(method) with { FilterOffset = null },
            1 => Filter(method) with { FilterBody = null },
            2 => Filter(method) with { FilterBlock = null },
            3 => Filter(method) with { FilterBlock = new(9) },
            _ => Filter(method) with { FilterOffset = 4 },
        };

        var failure = Assert.Throws<InvalidOperationException>(() => _validator.Validate(clause, method));

        Assert.Contains("filter clause has no filter source and body", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ANonFilterClauseWithFilterFactsIsRejected(int fact)
    {
        var method = Method();
        var clause = fact switch
        {
            0 => Catch(method) with { FilterOffset = 0 },
            1 => Catch(method) with { FilterBody = StructuredSequence.Empty },
            _ => Catch(method) with { FilterBlock = Block(method).Id },
        };

        var failure = Assert.Throws<InvalidOperationException>(() => _validator.Validate(clause, method));

        Assert.Contains("non-filter clause carries filter facts", failure.Message, StringComparison.Ordinal);
    }
}
