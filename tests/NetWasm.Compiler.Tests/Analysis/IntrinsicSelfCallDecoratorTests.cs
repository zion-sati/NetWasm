// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A reachable [Intrinsic] method NetWasm has no intrinsic for, whose body calls itself before it branches or returns,
// fails the compile naming it; every other body goes on to the instruction analysis.
public sealed class IntrinsicSelfCallDecoratorTests
{
    private static readonly AssemblyIdentity Assembly = new("System.Private.CoreLib");
    private static readonly MethodDefinitionModel Self = Method(0x06000001, "ReciprocalEstimate", intrinsic: true);
    private static readonly MethodDefinitionModel Other = Method(0x06000002, "Other", intrinsic: false);

    [Theory]
    [InlineData("call")]
    [InlineData("callvirt")]
    public void ASelfCallingIntrinsicWithoutAnIntrinsicFailsTheCompile(string call)
    {
        var inner = new Inner();
        var decorator = new IntrinsicSelfCallDecorator(inner, new Calls(), new Registry(registered: false));
        var body = Body(Self, call == "call" ? CilOperation.Call : CilOperation.CallVirtual, Self);

        var failure = Assert.Throws<CompilerException>(() => decorator.Analyze(new(Instance(Self), body)));

        Assert.Equal(DiagnosticCode.UnsupportedCil, failure.Diagnostic.Code);
        Assert.StartsWith("ReciprocalEstimate is an [Intrinsic] method that calls itself", failure.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(0, inner.Calls);
    }

    [Theory]
    [InlineData("registered intrinsic")]
    [InlineData("not intrinsic")]
    [InlineData("branches first")]
    [InlineData("returns first")]
    [InlineData("calls another method")]
    [InlineData("calls what it cannot resolve")]
    [InlineData("ends without a call or an exit")]
    public void EveryOtherBodyGoesOnToTheAnalysis(string shape)
    {
        var inner = new Inner();
        var method = shape == "not intrinsic" ? Method(0x06000003, "Plain", intrinsic: false) : Self;
        var decorator = new IntrinsicSelfCallDecorator(inner, new Calls(), new Registry(registered: shape == "registered intrinsic"));
        var body = shape switch
        {
            "branches first" => new CilMethodBody(method, 2, [],
            [
                new(0, 1, CilOperation.Branch, new CilOperand.BranchTarget(1)),
                new(1, 2, CilOperation.Call, new CilOperand.MethodInstance(Instance(method))),
                new(2, 3, CilOperation.Return, new CilOperand.None()),
            ]),
            "returns first" => new CilMethodBody(method, 1, [], [new(0, 1, CilOperation.Return, new CilOperand.None())]),
            "calls another method" => Body(method, CilOperation.Call, Other),
            "ends without a call or an exit" => new CilMethodBody(method, 1, [], [new(0, 1, CilOperation.Nop, new CilOperand.None())]),
            "calls what it cannot resolve" => new CilMethodBody(method, 2, [],
            [
                new(0, 1, CilOperation.Call, new CilOperand.None()),
                new(1, 2, CilOperation.Return, new CilOperand.None()),
            ]),
            _ => Body(method, CilOperation.Call, method),
        };

        decorator.Analyze(new(Instance(method), body));

        Assert.Equal(1, inner.Calls);
    }

    [Fact]
    public void RequiresItsCollaboratorsAndRequest()
    {
        Assert.Throws<ArgumentNullException>(() => new IntrinsicSelfCallDecorator(null!, new Calls(), new Registry(false)));
        Assert.Throws<ArgumentNullException>(() => new IntrinsicSelfCallDecorator(new Inner(), null!, new Registry(false)));
        Assert.Throws<ArgumentNullException>(() => new IntrinsicSelfCallDecorator(new Inner(), new Calls(), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new IntrinsicSelfCallDecorator(new Inner(), new Calls(), new Registry(false)).Analyze(null!));
    }

    private static MethodDefinitionModel Method(int token, string name, bool intrinsic) =>
        new(new(Assembly, token), new(Assembly, 0x02000001), name, true, MethodSignatureModel.Create(CliValueKind.F8), 0)
        {
            IsIntrinsic = intrinsic,
        };

    private static MethodInstanceModel Instance(MethodDefinitionModel method) =>
        new(method, CliTypeIdentity.Named(Assembly, "System", "Math", false), [], method.Signature);

    // ldc.r8 0; call or callvirt target; ret.
    private static CilMethodBody Body(MethodDefinitionModel method, CilOperation call, MethodDefinitionModel target) =>
        new(method, 2, [],
        [
            new(0, 1, CilOperation.LoadFloat64, new CilOperand.ConstantF8(0)),
            new(1, 2, call, new CilOperand.MethodInstance(Instance(target))),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ]);

    private sealed class Inner : IReachabilityInstructionAnalyzer
    {
        public int Calls { get; private set; }

        public ReachabilityInstructionAnalysis Analyze(ReachabilityInstructionRequest request)
        {
            Calls++;
            return null!;
        }
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    private sealed class Registry(bool registered) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return registered && method == Self.Key;
        }
    }
}
