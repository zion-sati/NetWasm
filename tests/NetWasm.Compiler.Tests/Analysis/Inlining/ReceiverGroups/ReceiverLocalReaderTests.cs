// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ReceiverGroups;

public sealed class ReceiverLocalReaderTests
{
    private readonly ReceiverLocalReader _reader = new();

    [Theory]
    [InlineData("call", 1)]
    [InlineData("callvirt", 1)]
    [InlineData("newobj", null)]
    [InlineData("static", null)]
    [InlineData("reference type", null)]
    [InlineData("argument's address", null)]
    [InlineData("local's value", null)]
    [InlineData("unknown stack", null)]
    [InlineData("short stack", null)]
    [InlineData("pushed in another block", null)]
    public void AValueTypesInstanceCallReceivesALocalsAddress(string shape, int? local)
    {
        var method = shape == "reference type"
            ? Instance(Method("Read", 0, isStatic: false), CliTypeIdentity.Named(Assembly, "Fixture", "Box", isValueType: false))
            : Instance("Read", shape == "static");
        var body = Body([Integer, Point],
        [
            I(0, shape switch
            {
                "argument's address" => CilOperation.LoadArgumentAddress,
                "local's value" => CilOperation.LoadLocal,
                _ => CilOperation.LoadLocalAddress,
            }, Local(1)),
            I(1, shape switch
            {
                "callvirt" => CilOperation.CallVirtual,
                "newobj" => CilOperation.NewObject,
                _ => CilOperation.Call,
            }, Of(method)),
            I(2, CilOperation.Branch, Target(shape == "pushed in another block" ? 1 : 0)),
        ]);
        var producers = Producers(body, [], shape switch
        {
            "unknown stack" => null,
            "short stack" => [],
            _ => [CliValueKind.ManagedAddress],
        });

        Assert.Equal(local, _reader.Read(producers, 1));
    }

    [Fact]
    public void ItNeedsTheProducers() => Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, 0));
}
