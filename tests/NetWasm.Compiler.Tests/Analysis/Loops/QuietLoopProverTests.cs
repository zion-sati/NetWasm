// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A loop that cannot start a collection: it calls only address, index, size and vector intrinsics, and allocates
// nothing, except on its way to a throw.
public sealed class QuietLoopProverTests
{
    private static readonly QuietLoopProver Prover = new(new Intrinsics());

    public static TheoryData<string, bool> Shapes() => new()
    {
        { "arithmetic", true },
        { "an address intrinsic", true },
        { "a vector intrinsic", true },
        { "another intrinsic", false },
        { "a call", false },
        { "an allocation", false },
        { "a string", false },
        { "a call on its way to a throw", true },
        { "a call on its way to a throw of null", true },
        { "a call before something else", false },
        { "a call before the backward branch", false },
        { "a call followed by null and no throw", false },
        { "a call after the loop", true },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ShapeIsQuietOrNot(string shape, bool quiet)
    {
        // The loop runs from 1 to its backward branch at 4.
        (CilOperation, CilOperand)[] middle = shape switch
        {
            "arithmetic" => [Local(CilOperation.LoadLocal, 0), Op(CilOperation.Pop), Op(CilOperation.Nop)],
            "an address intrinsic" => [Call(Add), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "a vector intrinsic" => [Call(VectorAdd), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "another intrinsic" => [Call(Length), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "a call" => [Call(Other), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "an allocation" => [(CilOperation.NewArray, new CilOperand.None()), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "a string" => [(CilOperation.LoadString, new CilOperand.None()), Op(CilOperation.Nop), Op(CilOperation.Nop)],
            "a call on its way to a throw" => [Call(Other), Op(CilOperation.Throw), Op(CilOperation.Nop)],
            "a call on its way to a throw of null" => [Call(Other), Op(CilOperation.LoadNull), Op(CilOperation.Throw)],
            "a call before something else" => [Call(Other), Op(CilOperation.Pop), Op(CilOperation.Throw)],
            "a call before the backward branch" => [Op(CilOperation.Nop), Op(CilOperation.Nop), Call(Other)],
            "a call followed by null and no throw" => [Op(CilOperation.Nop), Call(Other), Op(CilOperation.LoadNull)],
            _ => [Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Nop)],
        };
        var body = Body([], [Op(CilOperation.Nop), .. middle, To(CilOperation.BranchIfTrue, 1), Call(Other), Op(CilOperation.Return)]);

        Assert.Equal(quiet, Prover.Proves(body.Instructions, 1, 4));
    }

    [Fact]
    public void IntrinsicsAreRequired() => Assert.Throws<ArgumentNullException>(() => new QuietLoopProver(null!));

    private static readonly MethodInstanceModel Add = Method(1);
    private static readonly MethodInstanceModel VectorAdd = Method(2);
    private static readonly MethodInstanceModel Length = Method(3);
    private static readonly MethodInstanceModel Other = Method(4);

    private static (CilOperation, CilOperand) Call(MethodInstanceModel method) => (CilOperation.Call, new CilOperand.MethodInstance(method));

    private static MethodInstanceModel Method(int id)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000100 + id),
            new(ValidationTestData.Assembly, 0x02000100), "M" + id, true, signature, 0);
        return new(definition, CliTypeIdentity.Named(ValidationTestData.Assembly, "System", "T", isValueType: false), [], signature);
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = (method.MetadataToken - 0x06000100) switch
            {
                1 => RuntimeIntrinsic.UnsafeAdd,
                2 => RuntimeIntrinsic.SimdAdd,
                _ => RuntimeIntrinsic.StringLength,
            };
            return method.MetadataToken - 0x06000100 is 1 or 2 or 3;
        }
    }
}
