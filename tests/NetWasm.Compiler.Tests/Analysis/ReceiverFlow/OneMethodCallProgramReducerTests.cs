// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A dispatched call whose receivers all run one method names it where only its own type's objects run it (a final
// method, or a sealed type's), keeping callvirt; everything else keeps its declaration. A final method, which the
// inliner may take, is named only where no call an inlined body brought has targets that depend on its receivers and the
// method named has no such call of its own, and the body then asks to be optimized again.
public sealed class OneMethodCallProgramReducerTests
{
    private static readonly AssemblyIdentity Assembly = new("OneMethodCalls");
    private static readonly CliTypeIdentity Operation = Type("IOp");
    private static readonly CliTypeIdentity Sealed = Type("Sealed");
    private static readonly CliTypeIdentity Open = Type("Open");
    private static readonly CliTypeIdentity Default = Type("IDefault");
    private static readonly CliTypeIdentity Point = Type("Point", valueType: true);
    private static readonly CliTypeIdentity Callback = Type("Callback");
    private static readonly MethodInstanceModel Caller = Method(Open, 1, isVirtual: false);
    private static readonly MethodInstanceModel Apply = Method(Operation, 2);
    private static readonly MethodInstanceModel SealedApply = Method(Sealed, 3);
    private static readonly MethodInstanceModel FinalApply = Method(Open, 4, isFinal: true);
    private static readonly MethodInstanceModel OpenApply = Method(Open, 5);
    private static readonly MethodInstanceModel DefaultApply = Method(Default, 6);
    private static readonly MethodInstanceModel PointText = Method(Point, 7);
    private static readonly MethodInstanceModel Invoke = Method(Callback, 8);
    private static readonly MethodInstanceModel Handled = Method(Sealed, 9, isFinal: true);
    private static readonly MethodInstanceModel Helper = Method(Sealed, 10, isStatic: true);
    private static readonly MethodInstanceModel Bodiless = Method(Sealed, 11, isFinal: true, hasBody: false);
    private static readonly MethodInstanceModel SealedOverride = Method(Sealed, 12);
    private static readonly MethodInstanceModel Wrapper = Method(Sealed, 14, isFinal: true);
    private static readonly MethodInstanceModel ReceiverTyped = Method(Sealed, 15, isVirtual: false);

    [Theory]
    [InlineData("every kind", new[] { 120 })]
    [InlineData("final", new[] { 130 })]
    [InlineData("final beside the method's own calls", new[] { 120, 130 })]
    [InlineData("final beside an inlined body's call", new int[0])]
    [InlineData("final beside an inlined body's named call", new[] { 120 })]
    [InlineData("final with calls of its own", new int[0])]
    public void ACallNamesItsOneMethodOnlyWhereOnlyItsTypeRunsIt(string calls, int[] renamed)
    {
        var body = new List<CilInstruction>();
        var sites = new Dictionary<string, DispatchCallSiteModel>(StringComparer.Ordinal);
        void Dispatch(int offset, MethodInstanceModel declaration, MethodInstanceModel? target, bool precise = true,
            CliTypeIdentity? receiver = null, CilOperation operation = CilOperation.CallVirtual, long key = 0)
        {
            body.Add(Instruction(offset, operation, new CilOperand.MethodInstance(declaration)) with { CallSite = key });
            if (target is null) return;
            var site = new DispatchCallSiteModel(Caller.CanonicalName, offset, declaration,
                [new(receiver ?? Sealed, target)])
            { PreciseTargets = precise };
            sites.Add(site.Key, site);
        }

        switch (calls)
        {
            case "every kind":
                Dispatch(2, Apply, SealedApply, operation: CilOperation.LoadVirtualFunction);
                body.Add(Instruction(9, CilOperation.Constrained, new CilOperand.TypeIdentity(Sealed)));
                Dispatch(10, Apply, SealedApply);
                Dispatch(20, PointText, PointText);
                Dispatch(30, Invoke, Invoke);
                Dispatch(35, Apply, SealedApply, operation: CilOperation.Call);
                Dispatch(40, Apply, target: null);
                Dispatch(50, Apply, SealedApply, precise: false);
                Dispatch(60, SealedApply, SealedApply);
                // A call the receiver's type decides, of a method that is not virtual.
                Dispatch(65, ReceiverTyped, ReceiverTyped);
                Dispatch(70, Apply, SealedApply, receiver: Point);
                Dispatch(80, Apply, DefaultApply);
                Dispatch(90, Apply, Handled);
                Dispatch(100, Apply, OpenApply);
                Dispatch(105, Apply, Helper);
                Dispatch(107, Apply, Bodiless);
                Dispatch(120, Apply, SealedOverride);
                // A final method where calls that depend on their receivers stay.
                Dispatch(130, Apply, FinalApply);
                break;
            case "final":
                // A call of a final method waits for no receivers.
                Dispatch(60, FinalApply, FinalApply);
                Dispatch(130, Apply, FinalApply);
                break;
            // The later builds find the receivers of the method's own calls by their keys.
            case "final beside the method's own calls":
                Dispatch(100, Apply, OpenApply, key: 1);
                Dispatch(120, Apply, SealedOverride, key: 2);
                Dispatch(130, Apply, FinalApply, key: 3);
                break;
            case "final beside an inlined body's call":
                Dispatch(100, Apply, OpenApply, key: -1);
                Dispatch(130, Apply, FinalApply, key: 3);
                break;
            case "final beside an inlined body's named call":
                Dispatch(120, Apply, SealedOverride, key: -1);
                Dispatch(130, Apply, FinalApply, key: 3);
                break;
            default:
                Dispatch(130, Apply, Wrapper);
                var own = new DispatchCallSiteModel(Wrapper.CanonicalName, 4, Apply, [new(Open, OpenApply)]);
                sites.Add(own.Key, own);
                break;
        }
        body.Add(Instruction(140, CilOperation.Return));
        var renames = new RenamedCalls();
        var receiverDependentCalls = new ReceiverDependentCallClassifier();
        var reducer = new OneMethodCallProgramReducer(new NoDelegatesBut(Callback), new HandledOnly(Handled),
            new Definitions(), receiverDependentCalls, new DispatchingMethodCollector(receiverDependentCalls), renames);
        var other = Method(Open, 13, isVirtual: false);
        var program = ConstantArgumentProgramReducerTests.Program(Managed(Caller, body)) with
        {
            DispatchCallSites = sites.ToImmutableDictionary(StringComparer.Ordinal).ToProgramDictionary(),
        };
        program = program with
        {
            Methods = program.Methods.Add(other.Definition.Key, Managed(other, [Instruction(0, CilOperation.Return)])),
        };

        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        var result = reducer.Reduce(program, ReachabilityRoots.Empty);

        if (renamed.Length == 0)
        {
            Assert.Empty(result);
            // Its own call named in a later round, the wrapper's IL, which the inliner reads, still makes it.
            Assert.Empty(reducer.Reduce(program with
            {
                DispatchCallSites = program.DispatchCallSites.Remove($"{Wrapper.CanonicalName}@{4:x8}"),
            }, ReachabilityRoots.Empty));
            Assert.Null(renames.Of(Caller.CanonicalName));
            return;
        }
        var (name, rewritten) = Assert.Single(result);
        Assert.Equal(Caller.CanonicalName, name);
        foreach (var (instruction, original) in rewritten.Instructions.Zip(body))
        {
            Assert.Equal(original.Operation, instruction.Operation);
            if (instruction.Operand is not CilOperand.MethodInstance { Value: var method }) continue;
            Assert.Equal(renamed.Contains(original.Offset)
                ? sites[$"{Caller.CanonicalName}@{original.Offset:x8}"].Targets[0].Method
                : ((CilOperand.MethodInstance)original.Operand).Value, method);
        }
        // Only a final method's rename lets the inliner take the call.
        Assert.Equal(renamed.Contains(130), rewritten.OptimizesAgain);
        var recorded = renames.Of(Caller.CanonicalName);
        Assert.NotNull(recorded);
        Assert.Equal(renamed, recorded.Keys.Order());
        var offset = renamed[0];
        Assert.Equal(new RenamedCall($"{Caller.CanonicalName}@{offset:x8}", Apply.CanonicalName,
            sites[$"{Caller.CanonicalName}@{offset:x8}"].Targets[0].Method.CanonicalName), recorded[offset]);
        Assert.Null(renames.Of(other.CanonicalName));
    }

    private static CliTypeIdentity Type(string name, bool valueType = false) =>
        CliTypeIdentity.Named(Assembly, "Fixture", name, valueType);

    private static MethodInstanceModel Method(CliTypeIdentity type, int token, bool isVirtual = true,
        bool isFinal = false, bool isStatic = false, bool hasBody = true) => new(
        new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000000 + token), "Apply", isStatic,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4), hasBody ? 0x2050 : 0)
        {
            IsVirtual = isVirtual,
            IsFinal = isFinal,
        },
        type, [], MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4));

    private static CilInstruction Instruction(int offset, CilOperation operation, CilOperand operand) =>
        new(offset, offset + 1, operation, operand);

    private static CilInstruction Instruction(int offset, CilOperation operation) =>
        Instruction(offset, operation, new CilOperand.None());

    private static ManagedMethodBody Managed(MethodInstanceModel method, IReadOnlyList<CilInstruction> instructions)
    {
        var body = new CilMethodBody(method.Definition, 8, [], [.. instructions]) { MethodInstance = method };
        return new(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private sealed class NoDelegatesBut(CliTypeIdentity type) : IDelegateTypeRecognizer
    {
        public bool Recognize(CliTypeIdentity candidate) => candidate.Equals(type);
    }

    private sealed class HandledOnly(MethodInstanceModel method) : ICompilerHandledCallClassifier
    {
        public bool Handles(MethodInstanceModel candidate) => candidate.CanonicalName == method.CanonicalName;
    }

    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Assembly, 0x02000001), "Fixture", identity.FullName!, identity.IsValueType, [], [])
            {
                IsSealed = identity.Equals(Sealed) || identity.Equals(Point) || identity.Equals(Callback),
                IsInterface = identity.Equals(Operation) || identity.Equals(Default),
            };
    }
}
