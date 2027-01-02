// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Analysis;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class ConstrainedGetTypeRewriterTests
{
    private static readonly CilOperand s_parameter = new CilOperand.TypeIdentity(CliTypeIdentity.GenericParameter(method: true, 0));

    [Fact]
    public void TheValueIsReadAndPutInABox()
    {
        var body = Body(new(0, 2, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), new(2, 8, CilOperation.Constrained, s_parameter),
            Call("GetType"), new(13, 14, CilOperation.Return, new CilOperand.None()));

        var read = Rewriter().Rewrite(body);

        Assert.Equal([body.Instructions[0], new(2, 3, CilOperation.LoadObject, s_parameter),
            new(3, 8, CilOperation.Box, s_parameter) { OriginalOffset = 2 }, .. body.Instructions[2..]], read.Instructions);
    }

    [Fact]
    public void AnyOtherCallStays()
    {
        CilMethodBody[] bodies =
        [
            Body(new(2, 8, CilOperation.Constrained, s_parameter), Call("Equals")),
            Body(new(2, 8, CilOperation.LoadLocal, new CilOperand.Index(0)), Call("GetType")),
        ];

        foreach (var body in bodies) Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Throws<ArgumentNullException>("calls", () => new ConstrainedGetTypeRewriter(null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter().Rewrite(null!));
    }

    private static ConstrainedGetTypeRewriter Rewriter() => new(new LibraryCallReader(new Analysis.Reachability.Expansion.World()));

    private static CilInstruction Call(string name) => new(8, 13, CilOperation.CallVirtual, new CilOperand.MethodInstance(
        ValidationTestData.Instance() with
        {
            Definition = ValidationTestData.Method() with { DeclaringType = new(new(CoreLibrary.Name), 0x02000001), Name = name },
        }));

    private static CilMethodBody Body(params CilInstruction[] instructions) => new(ValidationTestData.Method(), 2, [], [.. instructions]);
}
