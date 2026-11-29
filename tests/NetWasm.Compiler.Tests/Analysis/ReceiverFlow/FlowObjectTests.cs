// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// The flow's objects compare by what they are: an exact type by the type, a delegate by its type and its target's
// canonical name; none equals nothing.
public sealed class FlowObjectTests
{
    private static readonly AssemblyIdentity Assembly = new("FlowObjects");
    private static readonly CliTypeIdentity Action = CliTypeIdentity.Named(Assembly, "System", "Action", false);
    private static readonly CliTypeIdentity Func = CliTypeIdentity.Named(Assembly, "System", "Func", false);

    [Fact]
    public void AnExactTypeEqualsTheSameTypeOnly()
    {
        var exact = new FlowObject.Exact(Action);

        Assert.True(exact.Equals(new FlowObject.Exact(Action)));
        Assert.False(exact.Equals(new FlowObject.Exact(Func)));
        Assert.False(exact.Equals((FlowObject.Exact?)null));
        Assert.Equal(new FlowObject.Exact(Action).GetHashCode(), exact.GetHashCode());
    }

    [Fact]
    public void ADelegateEqualsOneOfTheSameTypeAndTarget()
    {
        var target = Target(1);
        var made = new FlowObject.Delegate(Action, target);

        Assert.True(made.Equals(new FlowObject.Delegate(Action, Target(1))));
        Assert.False(made.Equals(new FlowObject.Delegate(Func, target)));
        Assert.False(made.Equals(new FlowObject.Delegate(Action, Target(2))));
        Assert.False(made.Equals((FlowObject.Delegate?)null));
        Assert.Equal(new FlowObject.Delegate(Action, Target(1)).GetHashCode(), made.GetHashCode());
    }

    private static MethodInstanceModel Target(int token)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.Primitive("void", CliValueKind.Void), []);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}", true,
            signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Owner", false), [], signature);
    }
}
