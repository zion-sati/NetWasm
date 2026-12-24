// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using static NetWasm.Compiler.Core.Tests.JavaScriptInterop.BoundarySignatures;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

public sealed class JavaScriptImportSignatureValidatorTests
{
    private static readonly IJavaScriptImportSignatureValidator Validator = JavaScriptSignatureValidatorFactory.CreateImports();

    public static TheoryData<CliTypeIdentity, CliTypeIdentity, bool, string?> Signatures => new()
    {
        { Nothing, Int, false, null }, { Text, Text, false, null }, { Int, CliTypeIdentity.SzArray(Octet), false, null },
        { Nothing, Subscription, false, null }, { Nothing, CliTypeIdentity.SzArray(Text), false, null }, { Nothing, View, false, null },
        { Nothing, PlainAction, false, null }, { PlainTask, Int, false, null },
        { Unsupported, Int, false, "JSImport currently supports " }, { Nothing, Unsupported, false, "JSImport currently supports " },
        { PlainTask, View, false, "JSImport Span<T> and ReadOnlySpan<T> parameters " }, { Nothing, View, true, "JSImport Span<T> and ReadOnlySpan<T> parameters " },
        { PlainTask, Int, true, "JSImportPromise is the callback-compatible lowered form" },
        { TaskOf(Unsupported), Int, false, "JSImport Task and ValueTask results " },
        { Nothing, Int, true, "JSImportPromise requires success and failure delegate parameters " },
    };

    [Theory]
    [MemberData(nameof(Signatures))]
    public void AnImportTakesHostValuesViewsAndDelegates(CliTypeIdentity result, CliTypeIdentity parameter, bool isPromise, string? reason)
    {
        var actual = Validator.Validate(Signature(result, parameter), JavaScriptMarshalAs.None, isPromise, JavaScriptBoundaryShapes.StandardDelegateInvoke);

        if (reason is null) Assert.Null(actual);
        else Assert.StartsWith(reason, actual, StringComparison.Ordinal);
    }

    [Fact]
    public void ItsMarkersFit() => Assert.StartsWith("JSMarshalAs<JSType.String> does not fit",
        Validator.Validate(Signature(Nothing, Int), new(["String"], null), false, _ => null), StringComparison.Ordinal);

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var results = new JavaScriptAsyncResultValidator();
        var markers = new JavaScriptMarshalAsValidator(new JavaScriptMarkerMismatchFinder());
        var callbacks = new JavaScriptImportCallbackValidator();
        Assert.Throws<ArgumentNullException>("signature", () => Validator.Validate(null!, JavaScriptMarshalAs.None, false, _ => null));
        Assert.Throws<ArgumentNullException>("marshalAs", () => Validator.Validate(Signature(Nothing), null!, false, _ => null));
        Assert.Throws<ArgumentNullException>("invoke", () => Validator.Validate(Signature(Nothing), JavaScriptMarshalAs.None, false, null!));
        Assert.Throws<ArgumentNullException>("asyncResults", () => new JavaScriptImportSignatureValidator(null!, markers, callbacks));
        Assert.Throws<ArgumentNullException>("marshalAs", () => new JavaScriptImportSignatureValidator(results, null!, callbacks));
        Assert.Throws<ArgumentNullException>("callbacks", () => new JavaScriptImportSignatureValidator(results, markers, null!));
    }
}
