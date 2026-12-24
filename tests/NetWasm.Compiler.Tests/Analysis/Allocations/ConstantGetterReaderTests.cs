// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static ObjectReplacementFixtures;

public sealed class ConstantGetterReaderTests
{
    private static readonly MethodInstanceModel Getter = Returning(CliValueKind.I4);

    [Theory]
    [InlineData(CilOperation.LoadInt32, CliValueKind.I4)]
    [InlineData(CilOperation.LoadInt64, CliValueKind.I8)]
    [InlineData(CilOperation.LoadFloat32, CliValueKind.F4)]
    [InlineData(CilOperation.LoadFloat64, CliValueKind.F8)]
    [InlineData(CilOperation.LoadVector128, CliValueKind.V128)]
    [InlineData(CilOperation.LoadNull, CliValueKind.ManagedReference)]
    public void TheConstantABodyOnlyReturnsIsRead(CilOperation constant, CliValueKind kind) =>
        Assert.Equal(constant, Read(Returning(kind), new CilBuilder().Op(constant).Return())?.Operation);

    [Fact]
    public void NopsDecideNothing()
    {
        var read = Read(Getter, new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 7).Op(CilOperation.Nop).Return());

        Assert.Equal(new CilOperand.ConstantI4(7), read?.Operand);
    }

    // A return converts a constant of another kind to its own.
    [Fact]
    public void AConstantOfAnotherKindIsNotWhatTheCallReturns() =>
        Assert.Null(Read(Returning(CliValueKind.F4), new CilBuilder().Op(CilOperation.LoadFloat64).Return()));

    [Theory]
    [InlineData("a field")]
    [InlineData("a computation")]
    [InlineData("a throw")]
    [InlineData("nothing")]
    public void AnyOtherBodyIsRefused(string shape) => Assert.Null(Read(Getter, shape switch
    {
        "a field" => new CilBuilder().Access(CilOperation.LoadStaticField, First).Return(),
        "a computation" => new CilBuilder().Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Add).Return(),
        "a throw" => new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.Throw),
        _ => new CilBuilder().Return(),
    }));

    [Theory]
    [InlineData("instance")]
    [InlineData("virtual")]
    [InlineData("NoInlining")]
    [InlineData("needs a JavaScript host")]
    [InlineData("takes an argument")]
    [InlineData("another body runs")]
    [InlineData("runs a static constructor")]
    [InlineData("unreadable")]
    public void AMethodWhoseCallIsMoreThanItsConstantIsRefused(string shape)
    {
        var definition = Getter.Definition;
        var getter = shape switch
        {
            "instance" => Getter with { Definition = definition with { IsStatic = false } },
            "virtual" => Getter with { Definition = definition with { IsVirtual = true } },
            "NoInlining" => Getter with { Definition = definition with { IsNoInlining = true } },
            "needs a JavaScript host" => Getter with { Definition = definition with { RequiresJavaScriptHost = true } },
            "takes an argument" => Returning(CliValueKind.I4, Int32),
            _ => Getter,
        };

        Assert.Null(Read(getter, shape == "unreadable" ? null : Seven(),
            runs: shape != "another body runs", triggers: shape == "runs a static constructor"));
    }

    [Fact]
    public void AMissingMethodIsRefused() => Assert.Throws<ArgumentNullException>(() => Read(null!, Seven()));

    private static CilBuilder Seven() => new CilBuilder().Op(CilOperation.LoadInt32, 7).Return();

    private static CilInstruction? Read(MethodInstanceModel getter, CilBuilder? code, bool runs = true, bool triggers = false)
    {
        var program = new Program(code is null ? null : Body(code), runs, triggers);
        return new ConstantGetterReader(program, program, program).Read(getter);
    }

    private static MethodInstanceModel Returning(CliValueKind kind, params CliTypeIdentity[] parameters)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(kind), parameters);
        return new(new(new(Assembly, 0x06000003), PairKey, "get_Answer", true, signature, 1), Pair, [], signature);
    }

    private sealed class Program(CilMethodBody? body, bool runs, bool triggers) :
        ICalleeMethodBodyReader, IRunningBodyClassifier, IMethodInitializationTriggerClassifier
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? read) =>
            throw new NotSupportedException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? read) =>
            (read = body) is not null;

        public bool Runs(MethodDefinitionModel method) => runs;

        public bool Classify(MethodDefinitionModel method) => triggers;
    }
}
