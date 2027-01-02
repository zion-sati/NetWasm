// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class IntrinsicAddressClassifierTests
{
    private static readonly IntrinsicAddressClassifier Classifier = new(Carriers, Given);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void GivesBackAnAddressItHasNowhereToPut(string shape)
    {
        var (result, parameters, expected) = Cases[shape];

        Assert.Equal(expected, Classifier.GivesBack(Method(1, result, parameters)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new IntrinsicAddressClassifier(null!, Given));
        Assert.Throws<ArgumentNullException>(() => new IntrinsicAddressClassifier(Carriers, null!));
        Assert.Throws<ArgumentNullException>(() => Classifier.GivesBack(null!));
    }

    private static readonly Dictionary<string, (CliTypeIdentity Result, CliTypeIdentity[] Parameters, bool Expected)> Cases = new()
    {
        ["an address moved on"] = (To(Int32), [To(Int32), Native], true),
        ["a value read"] = (Int32, [To(Cell)], true),
        ["a pointer made"] = (Native, [To(Int32)], false),
        ["a ref struct taken"] = (Void, [To(Int32), View], false),
        ["a reference to a ref struct taken"] = (To(Int32), [To(View)], false),
    };
}
