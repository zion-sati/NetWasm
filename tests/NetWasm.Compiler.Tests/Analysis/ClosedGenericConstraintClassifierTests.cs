// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.GenericConstraints;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class ClosedGenericConstraintClassifierTests
{
    private static readonly CliTypeIdentity Type = CliTypeIdentity.Named(new AssemblyIdentity("Fixture"), "Fixture", "Box", false);

    [Fact]
    public void AnInstantiationTheValidatorAcceptsSatisfiesItsConstraints()
    {
        var validator = new Validator(null);

        Assert.True(new ClosedGenericConstraintClassifier(validator).Satisfies(Type));
        Assert.Same(Type, validator.Validated);
    }

    [Fact]
    public void AnInstantiationTheValidatorRejectsDoesNot()
    {
        var failure = new CompilerException(new CompilerDiagnostic(DiagnosticCode.RuntimeContract, "constraint"));

        Assert.False(new ClosedGenericConstraintClassifier(new Validator(failure)).Satisfies(Type));
    }

    [Fact]
    public void AnyOtherFailureOfTheValidatorEscapes()
    {
        var classifier = new ClosedGenericConstraintClassifier(new Validator(new InvalidOperationException("bug")));

        Assert.Throws<InvalidOperationException>(() => classifier.Satisfies(Type));
    }

    [Fact]
    public void RejectsAMissingValidatorOrType()
    {
        Assert.Throws<ArgumentNullException>(() => new ClosedGenericConstraintClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => new ClosedGenericConstraintClassifier(new Validator(null)).Satisfies(null!));
    }

    private sealed class Validator(Exception? failure) : IClosedGenericConstraintValidator
    {
        internal CliTypeIdentity? Validated { get; private set; }

        public void Validate(MethodInstanceModel method) => throw new NotSupportedException();

        public void Validate(CliTypeIdentity type)
        {
            Validated = type;
            if (failure is not null)
            {
                throw failure;
            }
        }
    }
}
