// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class CallIndirectTargetMatcherTests
{
    private static readonly AssemblyIdentity Core = new("System.Private.CoreLib");
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Named(Core, "System", "Object", false);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Named(Core, "System", "String", false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.FromStackKind(CliValueKind.I8);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private readonly CallIndirectTargetMatcher _matcher = new();

    [Fact]
    public void ValuesThatAreNotReferencesMustMatch()
    {
        var scalar = MethodSignatureModel.Create(CliValueKind.I4);

        Assert.True(_matcher.Matches(scalar, scalar));
        Assert.False(_matcher.Matches(scalar, MethodSignatureModel.Create(CliValueKind.Void)));
        Assert.False(_matcher.Matches(scalar, MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4)));
        Assert.False(_matcher.Matches(new(Void, [Int32]), new(Void, [Int64])));
    }

    // delegate*<object, string> converted to delegate*<string, object> still calls its method (C#'s function pointer
    // conversions; ECMA-335 I.8.7.1, method-signature compatible-with).
    [Fact]
    public void AReferenceMeetsAnyReference()
    {
        Assert.True(_matcher.Matches(new(String, [Object]), new(Object, [String])));
        Assert.True(_matcher.Matches(new(Int32, [Object, Int32]), new(Int32, [String, Int32])));
        Assert.False(_matcher.Matches(new(Int32, [Object]), new(Int32, [Int32])));
        Assert.False(_matcher.Matches(new(Object, []), new(Int32, [])));
    }
}
