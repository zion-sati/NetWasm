// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class ConvertedAddressDetectorTests
{
    private static readonly StackEffectResolver Effects = new(Called);
    private static readonly ConvertedAddressDetector Detector = new(Effects, ArgumentTypes);
    private static readonly MethodInstanceModel Reads = Method(9, Int32, [To(Int32)]);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AnAddressTakenAsSomethingElseIsFound(string shape)
    {
        var (result, write, expected) = Cases[shape];

        Assert.Equal(expected, Detected(Detector, Code(Method(1, result, [To(Int32), To(Int32), Native, Int32]), write)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ConvertedAddressDetector(null!, ArgumentTypes));
        Assert.Throws<ArgumentNullException>(() => new ConvertedAddressDetector(Effects, null!));
        Assert.Throws<ArgumentNullException>(() => Detector.Detect(null!, 0));
    }

    private static readonly Dictionary<string, (CliTypeIdentity Result, Func<CilBuilder, CilBuilder> Write, string Expected)> Cases = new()
    {
        ["read, written and passed on"] = (Void, static code => code.Argument(0).Op(CilOperation.Duplicate).Typed(CilOperation.LoadObject, Int32)
            .Typed(CilOperation.StoreObject, Int32).Argument(0).Call(Reads).Drop().Op(CilOperation.Return), ""),
        ["moved by an offset"] = (To(Int32), static code => code.Argument(0).Int(4).Op(CilOperation.Add).Int(4).Op(CilOperation.Subtract)
            .Op(CilOperation.Return), ""),
        ["the distance between two"] = (Void, static code => code.Argument(0).Argument(1).Op(CilOperation.Subtract).Drop().Op(CilOperation.Return),
            "Subtract"),
        ["compared"] = (Void, static code => code.Argument(0).Argument(1).Op(CilOperation.CompareEqual).Drop().Op(CilOperation.Return), ""),
        ["made a native int"] = (Void, static code => code.Argument(0).Op(CilOperation.ConvertNativeUInt).Drop().Op(CilOperation.Return),
            "ConvertNativeUInt"),
        ["a native int converted"] = (Void, static code => code.Argument(2).Op(CilOperation.ConvertNativeUInt).Drop().Op(CilOperation.Return), ""),
        ["kept in a local for addresses"] = (Void, static code => code.Argument(0).Set(AddressLocal).Op(CilOperation.Return), ""),
        ["kept in an argument for addresses"] = (Void, static code => code.Argument(0).Local(CilOperation.StoreArgument, 1).Op(CilOperation.Return), ""),
        ["bytes copied"] = (Void, static code => code.Argument(0).Argument(1).Int(4).Op(CilOperation.CopyBlock).Op(CilOperation.Return), "CopyBlock"),
    };
}
