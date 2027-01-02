// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

// The types, constructors and bodies the unused allocation tests share.
internal static class UnusedAllocationFixtures
{
    internal static readonly AssemblyIdentity Assembly = new("AllocationFixture");
    internal static readonly CliTypeIdentity ObjectType = CliTypeIdentity.Named(Assembly, "System", "Object", false);
    internal static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "", "Owner", false);
    internal static readonly CliTypeIdentity Value = CliTypeIdentity.Named(Assembly, "", "Value", true);
    internal static readonly CliTypeIdentity Static = CliTypeIdentity.Named(Assembly, "", "Static", false);
    internal static readonly MethodInstanceModel ObjectConstructor = Constructor(1, ObjectType, 0);
    internal static readonly CilOperand Field = new CilOperand.Entity(new(Assembly, 0x04000001));

    // Offsets are assigned when the body is built.
    internal static CilInstruction I(CilOperation operation, CilOperand? operand = null) =>
        new(0, 1, operation, operand ?? new CilOperand.None());

    internal static CilInstruction Arg(int index) => I(CilOperation.LoadArgument, new CilOperand.Index(index));

    // ldarg.0; call base constructor.
    internal static ImmutableArray<CilInstruction> Chain(MethodInstanceModel? chained = null) =>
        [Arg(0), I(CilOperation.Call, new CilOperand.MethodInstance(chained ?? ObjectConstructor))];

    internal static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(Constructor(99, Owner, 0).Definition, 4, [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
            [.. instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);

    internal static ImmutableArray<(MethodInstanceModel Constructor, CilMethodBody Body)> Constructs(
        MethodInstanceModel constructor, ImmutableArray<CilInstruction> instructions, int arguments,
        bool regions = false, bool returns = true) =>
        [(constructor, Body([.. instructions, .. returns ? [I(CilOperation.Return)] : Array.Empty<CilInstruction>()]) with
        {
            ExceptionRegions = regions ? [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] : [],
        })];

    internal static MethodInstanceModel Constructor(int token, CliTypeIdentity owner, int arguments, bool body = true)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, [.. Enumerable.Repeat(CliValueKind.I4, arguments)]);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), ".ctor", false, signature, body ? 1 : 0),
            owner, [], signature);
    }
}

// The metadata the actors read: the constructors' bodies, the called methods, the finalizers and the initialization triggers.
internal class AllocationWorld(ImmutableArray<(MethodInstanceModel Constructor, CilMethodBody Body)> constructors) :
    IMethodBodyReader, ICalleeMethodBodyReader, ICalledMethodResolver, IFinalizerResolver, IMethodInitializationTriggerClassifier,
    IConstantGetterReader
{
    public bool TryReadMethodBody(
        MethodDefinitionModel method,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
        new CalleeMethodBodyReader(this).TryReadMethodBody(method, out body);

    public bool TryReadMethodBody(
        MethodInstanceModel method,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
        new CalleeMethodBodyReader(this).TryReadMethodBody(method, out body);

    public bool Finalizable { get; init; }

    // Constructors of types with an explicit static constructor.
    public ImmutableHashSet<EntityKey> Initializing { get; init; } = [];

    public bool Classify(MethodDefinitionModel method) => Initializing.Contains(method.Key);

    // Methods a call of which only returns a constant.
    public ImmutableHashSet<EntityKey> Getters { get; init; } = [];

    public CilInstruction? Read(MethodInstanceModel getter) =>
        Getters.Contains(getter.Definition.Key) ? I(CilOperation.LoadInt32, new CilOperand.ConstantI4(7)) : null;

    public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => throw new InvalidOperationException();

    public CilMethodBody ReadMethodBody(MethodInstanceModel method) =>
        method.Equals(ObjectConstructor)
            ? Body([.. Array.Empty<CilInstruction>(), I(CilOperation.Return)])
            : constructors.Single(entry => entry.Constructor.Equals(method)).Body;

    public MethodInstanceModel? Resolve(CilInstruction instruction) =>
        instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;

    public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType) => Finalizable ? ObjectConstructor : null;
}
