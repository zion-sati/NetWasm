// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

public sealed class MemberSupportTargetResolverTests
{
    private const string SupportType = "System.Runtime.CompilerServices.RuntimeMemberExecution";

    private readonly ExecutionPlannerFixture _f = new();

    private MemberSupportTargetResolver Create() => new(_f, _f, _f, _f);

    [Fact]
    public void TheOneStaticMethodWithTheNameAndParameterCountIsResolved()
    {
        var target = _f.Method(1, "ThrowTargetInvocation", isStatic: true, parameters: [Scalar]);
        var otherCount = _f.Method(2, "ThrowTargetInvocation", isStatic: true);
        var otherName = _f.Method(3, "ThrowUnsupported", isStatic: true, parameters: [Scalar]);
        var instance = _f.Method(4, "ThrowTargetInvocation", parameters: [Scalar]);
        _f.RegisterType(SupportType, target, otherCount, otherName, instance);

        var resolved = Create().Resolve("ThrowTargetInvocation", 1);

        Assert.Same(target, resolved);
        Assert.Equal([SupportType], _f.Lookups);
        Assert.Equal([(target.Definition.Key, (CliGenericContext?)null)], _f.Resolutions);
    }

    [Fact]
    public void ATargetTheTypeDoesNotDefineIsAContractViolation()
    {
        _f.RegisterType(SupportType, _f.Method(1, "ThrowUnsupported", isStatic: true));

        var failure = Assert.Throws<CompilerException>(() => Create().Resolve("ThrowTargetInvocation", 0));

        Assert.Equal(DiagnosticCode.RuntimeContract, failure.Diagnostic.Code);
        Assert.Contains("'ThrowTargetInvocation'", failure.Diagnostic.Message);
        Assert.Empty(_f.Resolutions);
    }

    [Fact]
    public void TwoTargetsOfTheSameNameAndParameterCountAreAContractViolation()
    {
        _f.RegisterType(SupportType, _f.Method(1, "ThrowUnsupported", isStatic: true), _f.Method(2, "ThrowUnsupported", isStatic: true));

        var failure = Assert.Throws<CompilerException>(() => Create().Resolve("ThrowUnsupported", 0));

        Assert.Equal(DiagnosticCode.RuntimeContract, failure.Diagnostic.Code);
        Assert.Empty(_f.Resolutions);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new MemberSupportTargetResolver(null!, _f, _f, _f));
        Assert.Throws<ArgumentNullException>(() => new MemberSupportTargetResolver(_f, null!, _f, _f));
        Assert.Throws<ArgumentNullException>(() => new MemberSupportTargetResolver(_f, _f, null!, _f));
        Assert.Throws<ArgumentNullException>(() => new MemberSupportTargetResolver(_f, _f, _f, null!));
    }
}
