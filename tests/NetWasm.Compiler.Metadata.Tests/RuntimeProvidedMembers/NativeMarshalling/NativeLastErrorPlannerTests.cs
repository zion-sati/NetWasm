// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeLastErrorPlannerTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");

    // Before the call errno becomes zero; after it errno becomes the last P/Invoke error. The members are found once.
    [Fact]
    public void SetLastErrorClearsErrnoBeforeTheCallAndKeepsItAfter()
    {
        var members = new Members();
        var planner = new NativeLastErrorPlanner(members);

        var plan = planner.Plan(Import(MethodImportAttributes.SetLastError | MethodImportAttributes.CallingConventionCDecl));
        planner.Plan(Import(MethodImportAttributes.SetLastError));

        Assert.Equal([CilBodyElements.Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), CilBodyElements.Call(Members.Set)], plan.Clear);
        Assert.Equal([CilBodyElements.Call(Members.Get), CilBodyElements.Call(Members.Keep)], plan.Save);
        Assert.Equal(1, members.Finds);
    }

    // An import without it needs none of the members.
    [Fact]
    public void AnImportWithoutItAddsNothing()
    {
        var members = new Members();

        var plan = new NativeLastErrorPlanner(members).Plan(Import(MethodImportAttributes.CallingConventionCDecl));

        Assert.Empty(plan.Clear);
        Assert.Empty(plan.Save);
        Assert.Equal(0, members.Finds);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("members", () => new NativeLastErrorPlanner(null!));
        Assert.Throws<ArgumentNullException>("import", () => new NativeLastErrorPlanner(new Members()).Plan(null!));
    }

    private static NativeImportDeclaration Import(MethodImportAttributes attributes) =>
        new("mule", "f", attributes, IsVarArg: false, HasMarshalling: false, null);

    private sealed class Members : INativeLastErrorMemberFinder
    {
        public static readonly MethodInstanceModel Set = Member(1, "SetLastSystemError");
        public static readonly MethodInstanceModel Get = Member(2, "GetLastSystemError");
        public static readonly MethodInstanceModel Keep = Member(3, "SetLastPInvokeError");

        public int Finds { get; private set; }

        public NativeLastErrorMembers Find()
        {
            Finds++;
            return new(Set, Get, Keep);
        }

        private static MethodInstanceModel Member(int row, string name)
        {
            var definition = new MethodDefinitionModel(new(CoreLib, 0x06000000 + row), new(CoreLib, 0x02000001), name, true,
                new(CliValueKind.Void, []), 0);
            return new(definition, CliTypeIdentity.Named(CoreLib, "System.Runtime.InteropServices", "Marshal", false), [], definition.Signature);
        }
    }
}
