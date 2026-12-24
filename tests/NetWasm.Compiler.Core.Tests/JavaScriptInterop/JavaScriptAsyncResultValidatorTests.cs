// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using static NetWasm.Compiler.Core.Tests.JavaScriptInterop.BoundarySignatures;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

public sealed class JavaScriptAsyncResultValidatorTests
{
    private static readonly JavaScriptAsyncResultValidator Validator = new();

    public static TheoryData<CliTypeIdentity, bool> Results => new()
    {
        { PlainTask, true }, { TaskOf(Int), true }, { TaskOf(Text), true }, { TaskOf(CliTypeIdentity.SzArray(Octet)), true },
        { TaskOf(CliTypeIdentity.Named(new("NetWasm.CoreLib"), "System.Runtime.InteropServices.JavaScript", "JSObject", false)), true },
        { TaskOf(CliTypeIdentity.SzArray(Text)), true }, { TaskOf(Unsupported), false }, { TaskOf(Subscription), false },
    };

    [Theory]
    [MemberData(nameof(Results))]
    public void AResultIsWhatASynchronousCallReturns(CliTypeIdentity type, bool supported)
    {
        var reason = Validator.Validate(JavaScriptAsyncSignature.Classify(type), "JSImport");

        Assert.Equal(supported, reason is null);
        if (!supported) Assert.StartsWith("JSImport Task and ValueTask results currently support primitive scalars, ", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ADeclarationIsRequired() => Assert.Throws<ArgumentNullException>("declaration", () => Validator.Validate(default, null!));
}
