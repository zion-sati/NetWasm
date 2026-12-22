// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.JavaScriptInterop;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

public sealed class JavaScriptMarshalAsValidatorTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly MethodSignatureModel Signature = new(Int32, [Int32, Int32]);

    // A position without a marker keeps its default, and the first that does not fit is reported.
    [Theory]
    [InlineData(null, null, null, null)]
    [InlineData("Number", "Number", "Number", null)]
    [InlineData("Number", "Wrong", "Wrong", "JSMarshalAs<JSType.Wrong> does not fit the parameter 2, which takes JSType.Right")]
    [InlineData(null, null, "Wrong", "JSMarshalAs<JSType.Wrong> does not fit the result, which takes JSType.Right")]
    public void ItNamesThePositionAMarkerDoesNotFit(string? first, string? second, string? result, string? expected) =>
        Assert.Equal(expected, new JavaScriptMarshalAsValidator(new Mismatches()).Validate(Signature, new([first, second], result), _ => null));

    [Fact]
    public void ItsFinderIsRequired() =>
        Assert.Throws<ArgumentNullException>("mismatches", () => new JavaScriptMarshalAsValidator(null!));

    private sealed class Mismatches : IJavaScriptMarkerMismatchFinder
    {
        public string? Find(CliTypeIdentity type, string marker, Func<CliTypeIdentity, MethodSignatureModel?> invoke) =>
            marker == "Wrong" ? "Right" : null;
    }
}
