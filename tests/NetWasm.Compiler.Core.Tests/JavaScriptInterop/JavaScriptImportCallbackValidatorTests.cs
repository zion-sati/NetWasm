// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using static NetWasm.Compiler.Core.Tests.JavaScriptInterop.BoundarySignatures;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

public sealed class JavaScriptImportCallbackValidatorTests
{
    private const string Pair = "JSImportPromise requires success and failure delegate parameters ";
    private const string Shapes = "JSImportPromise requires Action<T> success and Action failure callbacks";
    private const string Values = "JSImport callbacks support primitive scalar, ";
    private static readonly JavaScriptImportCallbackValidator Validator = new();

    public static TheoryData<CliTypeIdentity, CliTypeIdentity[], bool, string?> Callbacks => new()
    {
        { Nothing, [Int], false, null }, { Nothing, [ActionOf(Int), FuncOf(Text)], false, null }, { Subscription, [PlainAction], false, null },
        { Subscription, [PlainAction, PlainAction], false, "a JSImport returning JSSubscription takes exactly one delegate parameter" },
        { Nothing, [ActionOf(Unsupported)], false, Values }, { Nothing, [FuncOf(Unsupported)], false, Values },
        { Nothing, [FuncOf(Int)], false, null },
        { Subscription, [Int, ActionOf(Int), PlainAction], true, null },
        { Subscription, [PlainAction], true, Pair }, { Nothing, [ActionOf(Int), PlainAction], true, Pair }, { Subscription, [ActionOf(Int), PlainAction, Int], true, Pair },
        { Subscription, [FuncOf(Int), PlainAction], true, Shapes }, { Subscription, [PlainAction, PlainAction], true, Shapes },
        { Subscription, [ActionOf(Int), FuncOf(Int)], true, Shapes }, { Subscription, [ActionOf(Int), ActionOf(Int)], true, Shapes },
        { Subscription, [ActionOf(Unsupported), PlainAction], true, Values },
    };

    [Theory]
    [MemberData(nameof(Callbacks))]
    public void ACallbackIsEnteredAsAnExport(CliTypeIdentity result, CliTypeIdentity[] parameters, bool isPromise, string? reason)
    {
        var actual = Validator.Validate(Signature(result, parameters), isPromise, JavaScriptBoundaryShapes.StandardDelegateInvoke);

        if (reason is null) Assert.Null(actual);
        else Assert.StartsWith(reason, actual, StringComparison.Ordinal);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("signature", () => Validator.Validate(null!, false, _ => null));
        Assert.Throws<ArgumentNullException>("invoke", () => Validator.Validate(Signature(Nothing), false, null!));
    }
}
