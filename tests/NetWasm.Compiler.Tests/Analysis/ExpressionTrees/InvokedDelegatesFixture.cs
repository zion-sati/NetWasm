// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// One delegate type, Fixture.Handler, and the InvokedDelegates methods, for the rules that lead a tree to them.
internal sealed class InvokedDelegatesFixture(MethodSignatureModel invoke) : IDelegateInvokeResolver, ITypedTreeMethodResolver
{
    private static readonly MethodSignatureModel None = MethodSignatureModel.Create(CliValueKind.Void);

    public DeclaredTypeFixture Handler { get; } = new("Fixture", "Handler", ("Invoke", false, invoke));

    public DeclaredTypeFixture Helpers { get; } = new("System.Linq.Expressions", "InvokedDelegates",
        ("Invoke", true, None), ("Method", true, None), ("RunInvoke", true, None), ("RunUnsupported", true, None), ("Other", true, None));

    public MethodInstanceModel? Resolve(CliTypeIdentity type) => type.Equals(Handler.Identity) ? Handler.Instance(0) : null;

    public MethodInstanceModel Resolve(string typeName, string methodName, CliTypeIdentity type)
    {
        Assert.Equal(Helpers.Type.FullName, typeName);
        return Helper(methodName, type);
    }

    public MethodInstanceModel Helper(string name, params CliTypeIdentity[] arguments) =>
        Helpers.Instance(Helpers.Type.Methods.IndexOf(Helpers.Type.Methods.Single(key => Helpers.GetMethod(key).Name == name)), arguments);

    // The name and type arguments of the method an instruction calls.
    public static (string Name, ImmutableArray<CliTypeIdentity> Arguments) Called(CilInstruction instruction)
    {
        Assert.Equal(CilOperation.Call, instruction.Operation);
        var method = Assert.IsType<CilOperand.MethodInstance>(instruction.Operand).Value;
        return (method.Definition.Name, method.MethodArguments);
    }
}
