// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// Each stack kind resolves to the one matcher that takes it, and any other to none; a second matcher for a kind, or a
// matcher that takes none, fails when the registry is built.
public sealed class AddressedVariableAccessMatcherRegistryTests
{
    [Fact]
    public void AKindResolvesToTheMatcherThatTakesIt()
    {
        var numbers = new Matcher(CliValueKind.I4, CliValueKind.F8);
        var references = new Matcher(CliValueKind.ManagedReference);
        var registry = new AddressedVariableAccessMatcherRegistry([numbers, references]);

        Assert.Same(numbers, registry.Resolve(CliValueKind.I4));
        Assert.Same(numbers, registry.Resolve(CliValueKind.F8));
        Assert.Same(references, registry.Resolve(CliValueKind.ManagedReference));
        Assert.Null(registry.Resolve(CliValueKind.ValueType));
    }

    [Fact]
    public void ASecondMatcherForAKindFails()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new AddressedVariableAccessMatcherRegistry([new Matcher(CliValueKind.I8), new Matcher(CliValueKind.F4, CliValueKind.I8)]));

        Assert.Equal("Stack kind 'I8' has more than one addressed variable access matcher.", failure.Message);
    }

    [Fact]
    public void AMatcherThatTakesNoKindFails()
    {
        Assert.Equal("Matcher matches no stack kind.",
            Assert.Throws<InvalidOperationException>(() => new AddressedVariableAccessMatcherRegistry([new Matcher()])).Message);
        Assert.Throws<InvalidOperationException>(() => new AddressedVariableAccessMatcherRegistry([new Unset()]));
    }

    [Fact]
    public void MissingMatchersFail()
    {
        Assert.Throws<ArgumentNullException>(() => new AddressedVariableAccessMatcherRegistry(null!));
        Assert.Throws<ArgumentNullException>(() => new AddressedVariableAccessMatcherRegistry([null!]));
    }

    private sealed class Matcher(params CliValueKind[] kinds) : IAddressedVariableAccessMatcher
    {
        public ImmutableArray<CliValueKind> Kinds { get; } = [.. kinds];

        public WholeVariableAccess? Match(CilInstruction access, CliTypeIdentity variable) => throw new NotSupportedException();
    }

    private sealed class Unset : IAddressedVariableAccessMatcher
    {
        public ImmutableArray<CliValueKind> Kinds => default;

        public WholeVariableAccess? Match(CilInstruction access, CliTypeIdentity variable) => throw new NotSupportedException();
    }
}
