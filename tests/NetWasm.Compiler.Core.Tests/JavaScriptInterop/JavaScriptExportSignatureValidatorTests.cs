// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using static NetWasm.Compiler.Core.Tests.JavaScriptInterop.BoundarySignatures;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

public sealed class JavaScriptExportSignatureValidatorTests
{
    private static readonly IJavaScriptExportSignatureValidator Validator = JavaScriptSignatureValidatorFactory.CreateExports();

    public static TheoryData<CliTypeIdentity, CliTypeIdentity, string?> Signatures => new()
    {
        { Nothing, Int, null }, { Int, Text, null }, { Text, Int, null }, { PlainTask, Text, null }, { TaskOf(Int), Int, null },
        { Nothing, Unsupported, "JSExport currently supports " }, { Unsupported, Int, "JSExport currently supports " },
        { Nothing, PlainAction, "JSExport currently supports " },
        { PlainTask, Unsupported, "asynchronous JSExport currently supports " }, { TaskOf(Unsupported), Int, "JSExport Task and ValueTask results " },
    };

    [Theory]
    [MemberData(nameof(Signatures))]
    public void AnExportTakesScalarsAndReferences(CliTypeIdentity result, CliTypeIdentity parameter, string? reason)
    {
        var actual = Validator.Validate(Signature(result, parameter), JavaScriptMarshalAs.None);

        if (reason is null) Assert.Null(actual);
        else Assert.StartsWith(reason, actual, StringComparison.Ordinal);
    }

    // An export takes no delegate, so no marker is a Function.
    [Fact]
    public void ItsMarkersFit() =>
        Assert.StartsWith("JSMarshalAs<JSType.String> does not fit", Validator.Validate(Signature(Nothing, Int), new(["String"], null)), StringComparison.Ordinal);

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("signature", () => Validator.Validate(null!, JavaScriptMarshalAs.None));
        Assert.Throws<ArgumentNullException>("marshalAs", () => Validator.Validate(Signature(Nothing), null!));
        Assert.Throws<ArgumentNullException>("asyncResults", () => new JavaScriptExportSignatureValidator(null!, new JavaScriptMarshalAsValidator(new JavaScriptMarkerMismatchFinder())));
        Assert.Throws<ArgumentNullException>("marshalAs", () => new JavaScriptExportSignatureValidator(new JavaScriptAsyncResultValidator(), null!));
    }
}
