// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class MethodInstanceComparerTests
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    [Fact]
    public void MethodsAreOrderedByTokenAssemblyAndName()
    {
        MethodInstanceModel[] ordered = [Method("Lib", 1), Method("App", 2, Object), Method("App", 2, String), Method("Lib", 2), Method("App", 3)];

        Assert.Equal(ordered, ordered.Reverse().Order(MethodInstanceComparer.Instance));
        Assert.Equal(0, MethodInstanceComparer.Instance.Compare(ordered[1], Method("App", 2, Object)));
        Assert.Throws<ArgumentNullException>("x", () => MethodInstanceComparer.Instance.Compare(null, ordered[0]));
        Assert.Throws<ArgumentNullException>("y", () => MethodInstanceComparer.Instance.Compare(ordered[0], null));
    }

    private static MethodInstanceModel Method(string assembly, int token, params CliTypeIdentity[] arguments)
    {
        var identity = new AssemblyIdentity(assembly);
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []);
        return new(new(new(identity, 0x06000000 + token), new(identity, 0x02000001), "M", true, signature, arguments.Length),
            CliTypeIdentity.Named(identity, "Test", "Program", false), [.. arguments], signature);
    }
}
