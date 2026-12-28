// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

public sealed class TypedTreeMethodResolverTests
{
    private static readonly MethodSignatureModel None = MethodSignatureModel.Create(CliValueKind.Void);
    private static readonly DeclaredTypeFixture Helpers = new("System.Linq.Expressions", "InvokedDelegates", ("Invoke", true, None), ("Method", true, None));

    [Fact]
    public void AMethodIsMadeForTheType()
    {
        var method = new TypedTreeMethodResolver(Helpers, Helpers, Helpers, Helpers).Resolve(Helpers.Type.FullName, "Method", Helpers.Identity);

        Assert.Equal("Method", method.Definition.Name);
        Assert.Equal([Helpers.Identity], method.MethodArguments.AsEnumerable());
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndArguments()
    {
        Assert.Throws<ArgumentNullException>("types", () => new TypedTreeMethodResolver(null!, Helpers, Helpers, Helpers));
        Assert.Throws<ArgumentNullException>("methods", () => new TypedTreeMethodResolver(Helpers, null!, Helpers, Helpers));
        Assert.Throws<ArgumentNullException>("methodInstances", () => new TypedTreeMethodResolver(Helpers, Helpers, null!, Helpers));
        Assert.Throws<ArgumentNullException>("symbols", () => new TypedTreeMethodResolver(Helpers, Helpers, Helpers, null!));
        var resolver = new TypedTreeMethodResolver(Helpers, Helpers, Helpers, Helpers);
        Assert.Throws<ArgumentNullException>("typeName", () => resolver.Resolve(null!, "Method", Helpers.Identity));
        Assert.Throws<ArgumentNullException>("methodName", () => resolver.Resolve("Type", null!, Helpers.Identity));
        Assert.Throws<ArgumentNullException>("type", () => resolver.Resolve("Type", "Method", null!));
    }
}
