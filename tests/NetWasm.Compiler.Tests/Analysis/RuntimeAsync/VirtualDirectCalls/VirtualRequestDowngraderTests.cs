// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls;

// A request no call keeps becomes a nop, and the await the lowering wrote for both paths becomes the returned task's.
public sealed class VirtualRequestDowngraderTests
{
    private readonly FixtureRuntime _runtime = new();
    private readonly Siblings _siblings;

    public VirtualRequestDowngraderTests() => _siblings = new Siblings(_runtime);

    // The lowering's IsCompleted test, suspension and result for both paths become IsCompletedAt, SuspendOn (where the
    // await suspends on the task) and GetResultAt through the task's address; one suspended anywhere keeps its suspension.
    [Theory]
    [InlineData("SuspendVirtual", "SuspendOn", false)]
    [InlineData("SuspendVirtualAnywhere", "SuspendVirtualAnywhere", false)]
    [InlineData("SuspendVirtual", "SuspendOn", true)]
    public void ADroppedRequestsAwaitBecomesTheTasks(string suspension, string suspended, bool withResult)
    {
        var body = Request(Await(_runtime, suspension, withResult));

        var downgraded = Downgrader().Downgrade(body, new HashSet<int> { 0 });

        Assert.Equal(
            ["nop", "callvirt Declared", "stloc", "ldloca", "IsCompletedAt", "pop", "ldnull", "ldnull", "ldc", suspended, "nop", "nop",
                "pop", "ldloca", "GetResultAt", "ret"],
            downgraded.Instructions.Select(Describe));
        // A task with a result takes it with the helper of its own awaited type and type argument.
        var getResult = Assert.IsType<CilOperand.MethodInstance>(downgraded.Instructions[^2].Operand).Value;
        Assert.Equal(withResult ? [IntegerType] : [], getResult.MethodArguments);
        Assert.Equal(withResult ? IntegerType : VoidType, getResult.Signature.ReturnSignatureType);
    }

    [Fact]
    public void AsksForTheSiblingsOfTheHelpersItReplaces()
    {
        Downgrader().Downgrade(Request(Await(_runtime, "SuspendVirtual")), new HashSet<int> { 0 });

        Assert.Equal([("VirtualDone", "IsCompletedAt"), ("SuspendVirtual", "SuspendOn"), ("VirtualDone", "GetResultAt")],
            _siblings.Asked);
    }

    // An await not found as the lowering wrote it (a helper missing, its temporary another local, or its helpers past the
    // next request) keeps the sequence for both paths, which serves a task too.
    [Theory]
    [InlineData("no VirtualDone")]
    [InlineData("no suspension")]
    [InlineData("no VirtualResumed")]
    [InlineData("no result")]
    [InlineData("another temporary")]
    [InlineData("a request right after")]
    public void AnAwaitWrittenOtherwiseKeepsItsSequence(string change)
    {
        var declaration = Method(13, "Declared");
        var await = Await(_runtime, "SuspendVirtual");
        string? removed = change switch
        {
            "no VirtualDone" => "VirtualDone",
            "no suspension" => "SuspendVirtual",
            "no VirtualResumed" => "VirtualResumed",
            "no result" => "VirtualVoid",
            _ => null,
        };
        if (removed is not null) await = [.. await.Select(instruction => Called(instruction) == removed ? Nop() : instruction)];
        if (change == "another temporary")
            await = [.. await.Select((instruction, index) => index == 8 ? instruction with { Operand = new CilOperand.Index(1) } : instruction)];
        CilInstruction[] code = change == "a request right after"
            ? [Call(_runtime.Get("CallDirectVirtual")), Call(declaration, CilOperation.CallVirtual), Call(_runtime.Get("CallDirectVirtual")),
                Call(Method(10, "Lowered"), CilOperation.CallVirtual), .. await]
            : [Call(_runtime.Get("CallDirectVirtual")), Call(declaration, CilOperation.CallVirtual), .. await];

        var downgraded = Downgrader().Downgrade(Managed(Method(20, "Caller"), code).Body, new HashSet<int> { 0 });

        Assert.Equal("nop", Describe(downgraded.Instructions[0]));
        Assert.DoesNotContain(downgraded.Instructions, instruction => Called(instruction) is "IsCompletedAt" or "GetResultAt" or "SuspendOn");
        Assert.Equal(code.Length, downgraded.Instructions.Length);
    }

    // Each request is its own: the one not asked for keeps its call and its await.
    [Fact]
    public void ARequestNotAskedForIsLeftAlone()
    {
        var declaration = Method(13, "Declared");
        CilInstruction[] first = [Call(_runtime.Get("CallDirectVirtual")), Call(declaration, CilOperation.CallVirtual), .. Await(_runtime, "SuspendVirtual")];
        CilInstruction[] second = [Call(_runtime.Get("CallDirectVirtual")), Call(declaration, CilOperation.CallVirtual), .. Await(_runtime, "SuspendVirtual")];
        var body = Managed(Method(20, "Caller"), [.. first, .. second]).Body;

        var downgraded = Downgrader().Downgrade(body, new HashSet<int> { first.Length });

        Assert.Equal(["CallDirectVirtual", "callvirt Declared"], downgraded.Instructions.Take(2).Select(Describe));
        Assert.Contains("VirtualDone", downgraded.Instructions.Take(first.Length).Select(Describe));
        Assert.Equal(["nop", "callvirt Declared"], downgraded.Instructions.Skip(first.Length).Take(2).Select(Describe));
        Assert.Contains("IsCompletedAt", downgraded.Instructions.Skip(first.Length).Select(Describe));
    }

    [Fact]
    public void NoRequestAskedForChangesNothing()
    {
        var body = Request(Await(_runtime, "SuspendVirtual"));

        var downgraded = Downgrader().Downgrade(body, new HashSet<int>());

        Assert.Equal(body.Instructions.Select(Describe), downgraded.Instructions.Select(Describe));
        Assert.Empty(_siblings.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var body = Request(Await(_runtime, "SuspendVirtual"));

        Assert.Throws<ArgumentNullException>(() => new VirtualRequestDowngrader(null!));
        Assert.Throws<ArgumentNullException>(() => Downgrader().Downgrade(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Downgrader().Downgrade(body, null!));
    }

    private VirtualRequestDowngrader Downgrader() => new(_siblings);

    // A lowered method's request, its call to Declared, and the await.
    private CilMethodBody Request(CilInstruction[] await) =>
        Caller(_runtime, 20, Method(13, "Declared"), await).Body;

    private sealed class Siblings(FixtureRuntime runtime) : IAwaitHelperSiblingFinder
    {
        public List<(string Helper, string Name)> Asked { get; } = [];

        public MethodInstanceModel Find(MethodInstanceModel helper, string name)
        {
            Asked.Add((helper.Definition.Name, name));
            return runtime.Get(name, helper.Definition.GenericArity == 1);
        }
    }
}
