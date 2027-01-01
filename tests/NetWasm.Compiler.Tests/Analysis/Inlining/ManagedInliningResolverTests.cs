// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Analysis.Inlining.ReceiverDereferences;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

public sealed class ManagedInliningResolverTests
{
    [Fact]
    public void ResolvesStaticByReferenceLeaf()
    {
        var fixture = new Fixture();

        var result = fixture.Resolver().Resolve(fixture.Request());

        Assert.NotNull(result);
        Assert.Same(fixture.Target, result.Method);
        Assert.Equal(
            fixture.Body with { MethodInstance = fixture.Target },
            result.Body);
        Assert.Same(fixture.Target, result.Body.MethodInstance);
        Assert.Equal(1, fixture.SpecializerCalls);
        Assert.Equal(1, fixture.BodyValidationCalls);
        Assert.NotEmpty(result.InstructionEntryStacks);
    }

    [Fact]
    public void ResolvesAggressiveScalarLeaf()
    {
        var fixture = new Fixture(
            byReferenceParameter: false,
            aggressive: true);

        Assert.NotNull(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Theory]
    [InlineData(AggregateWrapper.Valid)]
    [InlineData(AggregateWrapper.WithConstant)]
    public void ResolvesAggregateAddressForwardingWrapper(AggregateWrapper wrapper)
    {
        var fixture = new Fixture(
            byReferenceParameter: false,
            aggregateWrapper: wrapper);

        Assert.NotNull(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Theory]
    [InlineData(AggregateWrapper.NoAddress)]
    [InlineData(AggregateWrapper.ScalarAddress)]
    [InlineData(AggregateWrapper.HasLocal)]
    [InlineData(AggregateWrapper.UnsupportedOperation)]
    [InlineData(AggregateWrapper.DifferentReturn)]
    [InlineData(AggregateWrapper.NoCall)]
    [InlineData(AggregateWrapper.BadAddressIndex)]
    [InlineData(AggregateWrapper.BadReturnIndex)]
    public void RejectsIncompleteAggregateWrapperProof(AggregateWrapper wrapper)
    {
        var fixture = new Fixture(
            byReferenceParameter: false,
            aggregateWrapper: wrapper);

        Assert.Null(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Theory]
    [InlineData(CilOperation.Call, false, false)]
    [InlineData(CilOperation.Call, true, false)]
    [InlineData(CilOperation.CallVirtual, false, false)]
    [InlineData(CilOperation.CallVirtual, true, true)]
    public void ResolvesDirectReferenceInstanceFieldAccessor(
        CilOperation operation,
        bool isVirtual,
        bool isFinal)
    {
        var fixture = new Fixture(
            callOperation: operation,
            instanceFieldAccessor: true,
            isVirtual: isVirtual,
            isFinal: isFinal);

        Assert.NotNull(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Fact]
    public void ResolvesReferenceFieldAddressAccessorWithNops()
    {
        var fixture = new Fixture(
            callOperation: CilOperation.CallVirtual,
            instanceFieldAccessor: true,
            fieldOperation: CilOperation.LoadFieldAddress,
            includeAccessorNops: true);

        Assert.NotNull(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Fact]
    public void PreservesCallsThatTriggerTypeInitialization()
    {
        // A caller of another type must trigger the callee's type.
        var other = CliTypeIdentity.Named(new AssemblyIdentity("InliningTests"), "", "Other", false);
        var fixture = new Fixture
        {
            RequiresInitialization = true,
            CallerOf = target => target with { DeclaringType = other },
        };
        Assert.Null(fixture.Resolver().Resolve(fixture.Request()));
        Assert.Equal(0, fixture.SpecializerCalls);
    }

    // A static method of the caller's own type needs no trigger once the caller runs: a static method, constructor or
    // reference type's instance method of that type. Another type's method, the type's initializer, a value type's
    // instance method or another instantiation of a generic type still triggers it.
    [Theory]
    [InlineData("static", true)]
    [InlineData("constructor", true)]
    [InlineData("instance", true)]
    [InlineData("other type", false)]
    [InlineData("initializer", false)]
    [InlineData("value type instance", false)]
    [InlineData("other instantiation", false)]
    public void ACallOfTheCallersOwnTypeNeedsNoTrigger(string caller, bool inlined)
    {
        var fixture = new Fixture
        {
            RequiresInitialization = true,
            CallerOf = target =>
            {
                var declaring = caller switch
                {
                    "other type" => CliTypeIdentity.Named(new AssemblyIdentity("InliningTests"), "", "Other", false),
                    "value type instance" => CliTypeIdentity.Named(new AssemblyIdentity("InliningTests"), "", "Owner", true),
                    "other instantiation" => CliTypeIdentity.GenericInstantiation(target.DeclaringType,
                        [CliTypeIdentity.Primitive("i8", CliValueKind.I8)]),
                    _ => target.DeclaringType,
                };
                var definition = new MethodDefinitionModel(new(new AssemblyIdentity("InliningTests"), 0x06000099),
                    target.Definition.DeclaringType,
                    caller switch { "constructor" => ".ctor", "initializer" => ".cctor", _ => "Caller" },
                    caller is "static" or "initializer" or "other type" or "other instantiation",
                    target.Definition.Signature, 1);
                return new MethodInstanceModel(definition, declaring, [], definition.Signature);
            },
        };
        Assert.True(fixture.Target.Definition.IsStatic);

        Assert.Equal(inlined, fixture.Resolver().Resolve(fixture.Request()) is not null);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void PreservesCallsTheCompilerReplaces(int kind)
    {
        // Runtime intrinsics and imports have placeholder or stub bodies.
        var fixture = new Fixture(import: kind) { IsIntrinsic = kind == 0, SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit };

        Assert.Null(fixture.Resolver().Resolve(fixture.Request()));
        Assert.Equal(0, fixture.SpecializerCalls);
    }

    [Fact]
    public void DisabledPolicyDoesNotConsultMetadata()
    {
        var resolver = new ManagedInliningResolver(
            new UnusedMethodBodyReader(),
            new UnusedMethodSpecializer(),
            new UnusedCalledMethodResolver(),
            new UnusedManagedInliningBodyValidator(),
            ManagedMethodInliningPolicy.Disabled, new Fixture(), new Fixture(), NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0);

        Assert.Null(resolver.Resolve(new(
            ValidationTestData.Instance(),
            new(0, 1, CilOperation.Call, new CilOperand.None()))));
    }

    [Theory]
    [InlineData(RejectedCandidate.Unresolved)]
    [InlineData(RejectedCandidate.NonCall)]
    [InlineData(RejectedCandidate.Instance)]
    [InlineData(RejectedCandidate.NoBody)]
    [InlineData(RejectedCandidate.NoInlining)]
    [InlineData(RejectedCandidate.NeedsJavaScriptHost)]
    [InlineData(RejectedCandidate.OpenLocal)]
    [InlineData(RejectedCandidate.Recursive)]
    [InlineData(RejectedCandidate.InlinedThrough)]
    [InlineData(RejectedCandidate.NotPriority)]
    [InlineData(RejectedCandidate.WrongBody)]
    [InlineData(RejectedCandidate.ExceptionRegion)]
    [InlineData(RejectedCandidate.Empty)]
    [InlineData(RejectedCandidate.ReturnNotLast)]
    [InlineData(RejectedCandidate.LocalTypeMismatch)]
    [InlineData(RejectedCandidate.StaticCallVirtual)]
    [InlineData(RejectedCandidate.ValueTypeInstance)]
    [InlineData(RejectedCandidate.OverridableCallVirtual)]
    [InlineData(RejectedCandidate.AttributeQuery)]
    [InlineData(RejectedCandidate.TypeTableScan)]
    public void PreservesCallsWithoutCompleteLeafProof(RejectedCandidate rejection)
    {
        var fixture = new Fixture(rejection: rejection);

        Assert.Null(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Fact]
    public void InlinesClosedConstructedMethods()
    {
        var fixture = new Fixture(constructed: true);

        Assert.Same(fixture.Target, fixture.Resolver().Resolve(fixture.Request())?.Method);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(6, false)]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(9, false)]
    public void ConstructedBodiesMoveOnlyWhenClosed(int shape, bool open)
    {
        var assembly = new AssemblyIdentity("InliningTests");
        var closed = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var parameter = CliTypeIdentity.GenericParameter(false, 0);
        var owner = CliTypeIdentity.Named(assembly, "", "Owner", false);
        var callee = new MethodDefinitionModel(new(assembly, 0x06000009), new(assembly, 0x02000001), "Other", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var field = new FieldDefinitionModel(new(assembly, 0x04000009), new(assembly, 0x02000001), "_value", CliValueKind.I4, true);
        (CilOperation Operation, CilOperand Operand) access = shape switch
        {
            0 => (CilOperation.LoadObject, new CilOperand.TypeIdentity(parameter)),
            1 => (CilOperation.Call, new CilOperand.MethodInstance(new(callee, parameter, [], callee.Signature))),
            2 => (CilOperation.Call, new CilOperand.MethodInstance(new(callee, owner, [parameter], callee.Signature))),
            3 => (CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(field, parameter, closed))),
            4 => (CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(field, owner, parameter))),
            5 => (CilOperation.Call, new CilOperand.MethodInstance(new(callee, owner, [closed], callee.Signature))),
            6 => (CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(field, owner, closed))),
            8 => (CilOperation.GetObjectType, new CilOperand.ExactType(parameter)),
            9 => (CilOperation.GetObjectType, new CilOperand.ExactType(owner)),
            _ => (CilOperation.LoadObject, new CilOperand.TypeIdentity(closed)),
        };
        var fixture = new Fixture(constructed: true, instructions:
        [
            new(0, 1, access.Operation, access.Operand),
            new(1, 2, CilOperation.Return, new CilOperand.None()),
        ]);

        Assert.Equal(open, fixture.Resolver().Resolve(fixture.Request()) is null);
    }

    [Theory]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    [InlineData(CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfNotEqual)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanSigned)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned)]
    public void ResolvesSupportedControlFlow(CilOperation operation)
    {
        var fixture = new Fixture(operation: operation);

        Assert.NotNull(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Fact]
    public void ResolvesMultipleReturns()
    {
        var fixture = new Fixture(rejection: RejectedCandidate.MultipleReturns);

        Assert.NotNull(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Fact]
    public void InlinesBodiesThatThrow()
    {
        var fixture = new Fixture(operation: CilOperation.Throw);

        Assert.NotNull(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Theory]
    // A value type's instance methods and constructors take it by address
    // from a direct call or a construction; an object's constructor needs an
    // allocation first.
    [InlineData(CilOperation.Call, true, true)]
    [InlineData(CilOperation.NewObject, true, true)]
    [InlineData(CilOperation.NewObject, false, false)]
    public void ValueTypeInstancesArriveByAddress(CilOperation operation, bool valueType, bool resolves)
    {
        var fixture = new Fixture(instanceFieldAccessor: true, callOperation: operation, valueType: valueType);

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request()) is not null);
    }

    [Theory]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.Leave)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    [InlineData(CilOperation.LocalAllocate)]
    public void RejectsExceptionalOperations(CilOperation operation)
    {
        var fixture = new Fixture(operation: operation);

        Assert.Null(fixture.Resolver().Resolve(fixture.Request()));
    }

    // A method with exception regions moves where the classifier takes it, with the instructions its regions need.
    [Theory]
    [InlineData(CilOperation.Leave, true, true)]
    [InlineData(CilOperation.EndFinally, true, true)]
    [InlineData(CilOperation.Rethrow, true, true)]
    [InlineData(CilOperation.EndFilter, true, false)]
    [InlineData(CilOperation.LocalAllocate, true, false)]
    [InlineData(CilOperation.Leave, false, false)]
    public void AMethodWithRegionsMovesWhereTheClassifierTakesIt(CilOperation operation, bool supported, bool resolves)
    {
        var fixture = new Fixture(operation: operation)
        {
            Regions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
            ProtectedCallees = new GivenProtectedCallees(supported),
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request()) is not null);
    }

    // The null check of a callvirt comes before the body, so an access inside a try block does not stand for it.
    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void ACallvirtTargetReadsItsReceiverOutsideATryBlock(int tryOffset, bool resolves)
    {
        var fixture = new Fixture(
            instanceFieldAccessor: true, callOperation: CilOperation.CallVirtual, includeAccessorNops: true)
        {
            Regions = [new(CilExceptionRegionKind.Finally, tryOffset == 0 ? 0 : 4, tryOffset == 0 ? 4 : 1, 5, 1, null, null)],
            ProtectedCallees = new GivenProtectedCallees(true),
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request()) is not null);
    }

    private sealed class GivenProtectedCallees(bool supports) : IProtectedCalleeClassifier
    {
        public bool Supports(MethodInstanceModel method, CilMethodBody body) => supports;
    }

    [Fact]
    public void RejectsInvalidControlFlowTargets()
    {
        var fixture = new Fixture(operation: CilOperation.Branch, invalidTarget: true);

        Assert.Null(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.CallIndirect)]
    [InlineData(CilOperation.NewObject)]
    public void AllowsNestedCallsWithoutRecursivelyInliningThem(CilOperation operation)
    {
        var fixture = new Fixture(operation: operation);

        Assert.NotNull(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Theory]
    [InlineData(false, CilOperation.Call, true)]
    [InlineData(true, CilOperation.Call, true)]
    [InlineData(true, CilOperation.CallVirtual, false)]
    public void ResolvesSmallCalleesAtTheSpeedLevel(bool instance, CilOperation operation, bool resolves)
    {
        // A scalar static leaf is no priority candidate, and an instance leaf is no field accessor.
        var fixture = new Fixture(byReferenceParameter: false, callOperation: operation, instance: instance)
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request()) is not null);
        var limited = new Fixture(byReferenceParameter: false, callOperation: operation, instance: instance);
        Assert.Null(limited.Resolver().Resolve(limited.Request()));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void NestedCallsTakeOnlySmallOrAggressiveCallees(bool nested, bool aggressive, bool resolves)
    {
        // A by-reference parameter makes the leaf a priority candidate of any size.
        var fixture = new Fixture(aggressive: aggressive);
        var request = fixture.Request() with { Nested = nested };

        Assert.Equal(resolves, fixture.Resolver().Resolve(request) is not null);
        var small = new Fixture { SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit };
        Assert.NotNull(small.Resolver().Resolve(small.Request() with { Nested = true }));
    }

    [Theory]
    [InlineData(CilOperation.NewArray, false, false, false)]
    [InlineData(CilOperation.Box, false, false, false)]
    [InlineData(CilOperation.NewObject, false, false, false)]
    [InlineData(CilOperation.NewObject, true, false, true)]
    // An exception constructed for a throw is the cold path.
    [InlineData(CilOperation.NewObject, false, true, true)]
    [InlineData(CilOperation.NewArray, false, true, false)]
    public void NestedCallsLeaveAllocatingCalleesAsCalls(CilOperation operation, bool valueType, bool thrown, bool resolves)
    {
        // Constructing a value type initializes storage in place rather than allocating.
        var constructed = valueType ? CliTypeIdentity.Named(new AssemblyIdentity("InliningTests"), "", "Value", true) : null;
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, 1, operation, operation == CilOperation.NewObject
                ? new CilOperand.MethodInstance(new(new(new(new AssemblyIdentity("InliningTests"), 0x06000009),
                    new(new AssemblyIdentity("InliningTests"), 0x02000002), ".ctor", false, MethodSignatureModel.Create(CliValueKind.Void), 1),
                    constructed ?? CliTypeIdentity.Named(new AssemblyIdentity("InliningTests"), "", "Reference", false), [],
                    MethodSignatureModel.Create(CliValueKind.Void)))
                : new CilOperand.None()),
            new(1, 2, thrown ? CilOperation.Throw : CilOperation.Nop, new CilOperand.None()),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };

        var resolver = fixture.Resolver();
        Assert.NotNull(resolver.Resolve(fixture.Request()));
        Assert.Equal(resolves, resolver.Resolve(fixture.Request() with { Nested = true }) is not null);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void TheSmallOnlyRoundsTakeOnlySmallCalleesThatDoNotAllocate(bool allocates, bool large, bool resolves)
    {
        // The callee asks to be inlined, which a nested round grants. The last rounds take only a small callee that
        // does not allocate.
        var fixture = new Fixture(byReferenceParameter: false, aggressive: true, instructions: large
            ? LeafBody(LeafShape.Straight, ManagedInliningResolver.SmallBodyInstructionLimit + 1)
            :
            [
                new(0, 1, allocates ? CilOperation.NewArray : CilOperation.Nop, new CilOperand.None()),
                new(1, 2, CilOperation.Nop, new CilOperand.None()),
                new(2, 3, CilOperation.Return, new CilOperand.None()),
            ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };

        var resolver = fixture.Resolver();
        Assert.NotNull(resolver.Resolve(fixture.Request() with { Nested = true }));
        Assert.Equal(resolves, resolver.Resolve(fixture.Request() with { Nested = true, SmallOnly = true }) is not null);
    }

    // .NET's JIT inlines a callee within its always-inline size at any depth, so the rounds that take only small
    // callees take one too, also when specialization made it more instructions than the small limit, as int.CompareTo's
    // two ifs become two selects in 17 instructions: here 15 IL bytes made 17. A callee past the size still stays a call.
    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Loops, 15, 2, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, 15, 2, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, 17, 0, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, 17, 0, false)]
    public void TheSmallOnlyRoundsTakeACalleeOfTheAlwaysInlineSize(
        ManagedMethodInliningPolicy policy, int ilBytes, int made, bool resolves)
    {
        var fixture = new Fixture(byReferenceParameter: false, instructions: LeafBody(LeafShape.Straight, ilBytes))
        {
            Specialize = body => body with
            {
                Instructions =
                [
                    .. body.Instructions.SkipLast(1),
                    .. Enumerable.Range(0, made).Select(index => new CilInstruction(ilBytes + index, ilBytes + index + 1,
                        CilOperation.LoadInt32, new CilOperand.ConstantI4(index)) { OriginalOffset = 0 }),
                    body.Instructions[^1],
                ],
            },
            Policy = policy,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(
            fixture.Request() with { Nested = true, SmallOnly = true, InLoop = true }) is not null);
    }

    // They also take a callee of the by-reference budget that a local's address goes to, as ReadOnlySpan<T>.Slice called on
    // a copy of a field: left a call, it keeps the local in memory. Not past the budget, not one that allocates, not in a loop.
    [Theory]
    [InlineData(true, false, false, 100, true)]
    [InlineData(false, false, false, 100, false)]
    [InlineData(true, true, false, 100, false)]
    [InlineData(true, false, true, 100, false)]
    [InlineData(true, false, false, 101, false)]
    public void TheSmallOnlyRoundsTakeACalleeThatKeepsALocalInMemory(bool address, bool allocates, bool inLoop, int ilBytes, bool resolves)
    {
        var body = LeafBody(LeafShape.Straight, ilBytes);
        var fixture = new Fixture(instructions: allocates ? [body[0] with { Operation = CilOperation.NewArray, Operand = new CilOperand.None() }, .. body.Skip(1)] : body)
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request() with
        {
            Nested = true,
            SmallOnly = true,
            InLoop = inLoop,
            LocalAddressArguments = address ? [0] : [],
        }) is not null);
    }

    [Theory]
    [InlineData("Ctor", true, false)]
    // Another static method of string, or an instance one named Ctor, is not the construction.
    [InlineData("Concat", true, true)]
    [InlineData("Ctor", false, true)]
    public void NestedCallsLeaveACalleeThatConstructsAStringAsACall(string name, bool isStatic, bool resolves)
    {
        // Specialization has turned the callee's newobj of a string into a call to string's static Ctor.
        var assembly = new AssemblyIdentity("InliningTests");
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
        var target = new MethodInstanceModel(
            new(new(assembly, 0x0600000b), new(assembly, 0x02000003), name, isStatic, signature, 1),
            CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false), [], signature);
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(target)),
            new(1, 2, CilOperation.Pop, new CilOperand.None()),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };

        var resolver = fixture.Resolver();
        Assert.NotNull(resolver.Resolve(fixture.Request()));
        Assert.Equal(resolves, resolver.Resolve(fixture.Request() with { Nested = true }) is not null);
    }

    [Theory]
    // A call in the caller's own body.
    [InlineData(ManagedMethodInliningPolicy.Speed, false, 3, 1, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 3, 1, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 17, 1, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, ManagedInliningResolver.ComposedBodyInstructionLimit - 3, 1, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, ManagedInliningResolver.ComposedBodyInstructionLimit - 2, 1, false, false, false)]
    // In a loop the wrapper is within the always-inline size and its callee asks to be inlined (see the next test).
    [InlineData(ManagedMethodInliningPolicy.Speed, true, ManagedInliningResolver.ComposedBodyInstructionLimit - 2, 1, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 3, 0, false, false)]
    // A call an earlier round exposed.
    [InlineData(ManagedMethodInliningPolicy.Speed, false, 3, 1, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 3, 1, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 17, 1, true, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, ManagedInliningResolver.ComposedBodyInstructionLimit - 3, 1, true, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 3, 0, true, false)]
    [InlineData(ManagedMethodInliningPolicy.Loops, true, 3, 1, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, true, 17, 1, true, false)]
    public void AWrapperOfAPriorityCalleeIsSmallWhileTheWholeFitsThePolicysBudgetInTheCallersOwnBody(
        ManagedMethodInliningPolicy policy, bool aggressive, int calleeInstructions, int calleeBody, bool nested,
        bool resolves, bool inLoop = true)
    {
        // The three-instruction wrapper calls another method with a constant, so it is no forwarder (see the next
        // test). An aggressive callee is a priority candidate, so a large one is composed into the wrapper: under the
        // speed policy, for a call in the caller's own body, the whole counts as small within the composed budget, and
        // otherwise only within the small limit, since the later rounds leave the callee a call. A small callee
        // composes like any small callee, and a callee with no body makes the wrapper large. The call is in a loop,
        // where the size tiers decide under either policy, unless the row says otherwise.
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(1, 2, CilOperation.Call, new CilOperand.None()),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ])
        {
            Policy = policy,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CalleeShape = (aggressive, calleeInstructions, calleeBody),
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request() with { Nested = nested, InLoop = inLoop }) is not null);
    }

    // Under the speed policy a loop in the caller's own body takes a wrapper within the JIT's always-inline size (16 IL
    // bytes) whose calls the next round inlines, however large the callee asking to be inlined: Guid.Equals(Guid) =>
    // EqualsCore(this, g). Not outside a loop, not a call an earlier round exposed, not a wrapper whose callee has no
    // body, and not a wrapper past the always-inline size. A wrapper whose by-reference callee stays a call, as
    // MemoryMarshal.TryGetArray did, stays a call too (AWrapperOfALargeByReferenceCalleeIsSmallOnlyWhenTheCalleeAsksToBeInlined).
    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Speed, 3, true, ManagedInliningResolver.ComposedBodyInstructionLimit + 10, 1, true, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, 3, true, ManagedInliningResolver.ComposedBodyInstructionLimit + 10, 1, false, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, 3, true, ManagedInliningResolver.ComposedBodyInstructionLimit + 10, 1, true, true, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, 3, true, ManagedInliningResolver.ComposedBodyInstructionLimit + 10, 0, true, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, ManagedInliningResolver.AlwaysInlineILBytes + 1, true, ManagedInliningResolver.ComposedBodyInstructionLimit + 10, 1, true, false, false)]
    public void UnderTheSpeedPolicyALoopTakesAnAlwaysSizedWrapperWhoseCallsTheNextRoundInlines(
        ManagedMethodInliningPolicy policy, int wrapperILBytes, bool aggressive, int calleeInstructions, int calleeBody,
        bool inLoop, bool nested, bool resolves)
    {
        // ldc.i4 0, spanning the bytes the row names less the call's and the return's, then the call and the return.
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, wrapperILBytes - 2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(wrapperILBytes - 2, wrapperILBytes - 1, CilOperation.Call, new CilOperand.None()),
            new(wrapperILBytes - 1, wrapperILBytes, CilOperation.Return, new CilOperand.None()),
        ])
        {
            Policy = policy,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CalleeShape = (aggressive, calleeInstructions, calleeBody),
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request() with { Nested = nested, InLoop = inLoop }) is not null);
    }

    // A static wrapper that only passes its arguments to a callee asking to be inlined, with the same signature, is a
    // forwarder (float.SinCos to MathF.SinCos): under the speed policy its call is the call to that callee, which a
    // nested round takes at any size, as the caller's own body does. The other policies keep the wrapper's budget.
    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Speed, 17, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, 17, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, ManagedInliningResolver.ComposedBodyInstructionLimit + 10, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, 17, true, false)]
    public void AForwarderToACalleeAskingToBeInlinedResolvesAsItsCallee(
        ManagedMethodInliningPolicy policy, int calleeInstructions, bool nested, bool resolves)
    {
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(1, 2, CilOperation.Call, new CilOperand.None()),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ])
        {
            Policy = policy,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CalleeShape = (true, calleeInstructions, 1),
        };

        var plan = fixture.Resolver().Resolve(fixture.Request() with { Nested = nested, InLoop = true });

        Assert.Equal(resolves, plan is not null);
        if (plan is not null)
        {
            Assert.Equal("Callee", plan.Method.Definition.Name);
        }
    }

    // A callee .NET marks [Intrinsic] need not ask to be inlined for its forwarder's call to be the call to it, where it
    // is small as specialized; a larger one leaves the forwarder a small method of its own.
    [Theory]
    [InlineData(3, "Callee")]
    [InlineData(ManagedInliningResolver.SmallBodyInstructionLimit + 1, "Leaf")]
    public void AForwarderToASmallIntrinsicMethodResolvesAsItsCallee(int calleeInstructions, string inlined)
    {
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(1, 2, CilOperation.Call, new CilOperand.None()),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CalleeShape = (false, calleeInstructions, 1),
            CalleeIntrinsic = true,
        };

        Assert.Equal(inlined, fixture.Resolver().Resolve(fixture.Request())?.Method.Definition.Name);
    }

    // A forwarder's call resolves as the call to its callee, which is a copy of a larger body where the call was inlined
    // through that callee. Inlined through the forwarder, it is taken twice more.
    [Fact]
    public void AForwarderToAMethodTheCallWasInlinedThroughStaysACall()
    {
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(1, 2, CilOperation.Call, new CilOperand.None()),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CalleeShape = (true, 17, 1),
        };
        var request = fixture.Request() with { Nested = true, InLoop = true };
        var callee = Assert.IsType<ManagedInliningPlan>(fixture.Resolver().Resolve(request)).Method;
        Assert.Equal("Callee", callee.Definition.Name);

        Assert.Null(fixture.Resolver().Resolve(request with
        {
            Call = request.Call with { InlinedFrom = new InlineChain(callee.CanonicalName, null) },
        }));
        var twice = new InlineChain(fixture.Target.CanonicalName, new InlineChain(fixture.Target.CanonicalName, null));
        Assert.Equal(callee, fixture.Resolver().Resolve(request with { Call = request.Call with { InlinedFrom = twice } })?.Method);
        Assert.Null(fixture.Resolver().Resolve(request with
        {
            Call = request.Call with { InlinedFrom = new InlineChain(fixture.Target.CanonicalName, twice) },
        }));
    }

    // A call a whole-program reduction chose (FewCallSiteInliningProgramReducer) is taken outside the caller's loops
    // whatever the callee's size, in a round that takes only small callees too, and as itself where its callee is a
    // forwarder; inside a loop, and where it was not chosen, the size tiers decide (off here, so it stays a call).
    [Theory]
    [InlineData(true, false, false, false, true)]
    [InlineData(true, false, true, false, true)]
    [InlineData(true, false, false, true, true)]
    [InlineData(true, true, false, false, false)]
    [InlineData(false, false, false, false, false)]
    public void AChosenCallIsTakenOutsideLoopsWhateverItsSize(bool chosen, bool inLoop, bool smallOnly, bool forwarder,
        bool resolves)
    {
        var fixture = forwarder
            ? new Fixture(byReferenceParameter: false, instructions:
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.Call, new CilOperand.None()),
                new(2, 3, CilOperation.Return, new CilOperand.None()),
            ])
            {
                CalleeShape = (true, 17, 1),
            }
            // A callee that branches and throws is no candidate of any tier, in a loop or not.
            : new Fixture(byReferenceParameter: false, instructions:
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
                new(2, 3, CilOperation.LoadNull, new CilOperand.None()),
                new(3, 4, CilOperation.Throw, new CilOperand.None()),
                new(4, 5, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(5, 6, CilOperation.Return, new CilOperand.None()),
            ]);
        var choices = new ProgramInliningChoices();
        if (chosen)
        {
            Assert.True(choices.Choose(fixture.Caller.CanonicalName, fixture.Target.CanonicalName));
        }

        var plan = fixture.Resolver(choices).Resolve(fixture.Request() with { InLoop = inLoop, SmallOnly = smallOnly });

        Assert.Equal(resolves, plan is not null);
        if (plan is not null)
        {
            Assert.Equal(fixture.Target, plan.Method);
        }
        // Not chosen, the wrapper is not taken itself: a forwarder resolves as its callee, the other stays a call.
        var unchosen = fixture.Request() with { InLoop = inLoop, SmallOnly = smallOnly };
        Assert.Equal(forwarder ? "Callee" : null, fixture.Resolver().Resolve(unchosen)?.Method.Definition.Name);
    }

    // A call the fusion planner chose is taken in a loop and in a round for small callees too, under the policy that weighs
    // size as well; not one the inliner can never take, nor one whose null check the callee does not make first.
    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Loops, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Disabled, true, false)]
    public void APlannedCallIsTakenWhateverItsSize(ManagedMethodInliningPolicy policy, bool planned, bool resolves)
    {
        // A callee that branches and throws is no candidate of any tier.
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(1, 2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            new(2, 3, CilOperation.LoadNull, new CilOperand.None()),
            new(3, 4, CilOperation.Throw, new CilOperand.None()),
            new(4, 5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(5, 6, CilOperation.Return, new CilOperand.None()),
        ])
        {
            Policy = policy,
        };
        var request = fixture.Request() with { Planned = planned, InLoop = true, SmallOnly = true };

        Assert.Equal(resolves, fixture.Resolver().Resolve(request) is not null);
    }

    [Theory]
    [InlineData(RejectedCandidate.NoInlining)]
    [InlineData(RejectedCandidate.NoBody)]
    [InlineData(RejectedCandidate.Recursive)]
    [InlineData(RejectedCandidate.NeedsJavaScriptHost)]
    public void APlannedCallTheInlinerCanNeverTakeStaysACall(RejectedCandidate rejection)
    {
        var fixture = new Fixture(byReferenceParameter: false, rejection: rejection);

        Assert.Null(fixture.Resolver().Resolve(fixture.Request() with { Planned = true }));
    }

    [Theory]
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes - 1, -1, false, "nop", true)]
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes, -1, false, "nop", false)]
    [InlineData(true, ManagedInliningResolver.ByReferenceBodyILBytes, -1, false, "nop", true)]
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes, 0, false, "nop", true)]
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes, 0, true, "nop", false)]
    // In a loop, past the budget, only a callee whose own loop loads the parameter that receives a local's address:
    // not one that reaches the local once, nor one whose loop loads another parameter.
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes, 0, true, "load", false)]
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes, 0, true, "loop", true)]
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes, 1, true, "loop", false)]
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes, -1, true, "loop", false)]
    public void AByReferenceCalleeIsAPriorityCandidateWithinTheJitsBudgetOrWhereItGetsALocalsAddress(
        bool aggressive, int instructions, int addressArgument, bool inLoop, string access, bool resolves)
    {
        // The size tiers are off, so only the priority tier can take the callee, anywhere. Each instruction is one byte
        // of IL, the head's included: the callee starts with a nop, a load through its by-reference parameter, or that
        // load inside a loop.
        CilInstruction[] head = access switch
        {
            "nop" => [new(0, 1, CilOperation.Nop, new CilOperand.None())],
            "load" =>
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.LoadObject, new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4))),
                new(2, 3, CilOperation.Pop, new CilOperand.None()),
            ],
            _ =>
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.LoadObject, new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4))),
                new(2, 3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
            ],
        };
        var fixture = new Fixture(aggressive: aggressive, instructions:
        [
            .. head,
            .. LeafBody(LeafShape.ManyBranches, instructions).Select(instruction => instruction with
            {
                Offset = instruction.Offset + head.Length,
                NextOffset = instruction.NextOffset + head.Length,
                Operand = instruction.Operand is CilOperand.BranchTarget target
                    ? new CilOperand.BranchTarget(target.Offset + head.Length)
                    : instruction.Operand,
            }),
        ]);

        var request = fixture.Request() with
        {
            LocalAddressArguments = addressArgument < 0 ? [] : [addressArgument],
            InLoop = inLoop,
        };
        Assert.Equal(resolves, fixture.Resolver().Resolve(request) is not null);
        // A nested round takes only what the callee asks for.
        Assert.Equal(aggressive, fixture.Resolver().Resolve(request with { Nested = true }) is not null);
    }

    public enum ReceiverBodyShape
    {
        // Checks, calls a throw helper that never returns on the failed path, and falls through: List<T>.Enumerator's
        // MoveNext.
        ThrowHelper,
        // The same, without the throw helper.
        Straight,
        // Throws an exception it constructs.
        Throws,
        // Loops back.
        BackwardBranch,
        // Allocates an array.
        Allocates,
        // Calls a method that returns, which the next round does not inline.
        Call,
        // Branches more often than the loop-body tier allows.
        ManyBranches,
    }

    // A value type's instance method called inside a loop on the address of one of the caller's locals, as a foreach
    // calls a struct enumerator's MoveNext: the speed policy takes it within the JIT's 128 IL bytes at a loop's call
    // site, past the 100 bytes of the by-reference tier, when it branches forward only, allocates nothing and leaves
    // only through a throw helper that never returns.
    [Theory]
    [InlineData(ReceiverBodyShape.ThrowHelper, 59, true)]
    [InlineData(ReceiverBodyShape.Straight, 59, true)]
    [InlineData(ReceiverBodyShape.ThrowHelper, 64, true)]
    [InlineData(ReceiverBodyShape.ThrowHelper, 65, false)]
    [InlineData(ReceiverBodyShape.Throws, 59, false)]
    [InlineData(ReceiverBodyShape.BackwardBranch, 59, false)]
    [InlineData(ReceiverBodyShape.Allocates, 59, false)]
    [InlineData(ReceiverBodyShape.Call, 59, false)]
    [InlineData(ReceiverBodyShape.ManyBranches, 59, false)]
    public void ALoopTakesAValueTypesMethodCalledOnALocalWithinTheJitsLoopBudget(
        ReceiverBodyShape shape, int instructions, bool resolves)
    {
        // Two IL bytes an instruction, as MoveNext's 117 bytes of IL hold about sixty: past the by-reference tier's 100.
        Fixture Callee(ManagedMethodInliningPolicy policy, bool valueType = true, bool instance = true) =>
            new(byReferenceParameter: false, instance: instance, valueType: valueType,
                instructions: Spaced(ReceiverBody(shape, instructions), 2))
            {
                Policy = policy,
                CalleeShape = shape == ReceiverBodyShape.Call
                    ? (false, ManagedInliningResolver.SmallBodyInstructionLimit + 1, 1)
                    : null,
            };

        var callee = Callee(ManagedMethodInliningPolicy.Speed);
        var request = callee.Request() with { InLoop = true, LocalAddressArguments = [0] };
        Assert.Equal(resolves, callee.Resolver().Resolve(request) is not null);
        // A call an earlier round exposed takes it too, as a foreach in an inlined helper; the rounds past the general
        // depth take only small callees.
        Assert.Equal(resolves, callee.Resolver().Resolve(request with { Nested = true }) is not null);
        Assert.Null(callee.Resolver().Resolve(request with { Nested = true, SmallOnly = true }));

        // Outside a loop, on an address that is not a local's, or on a local passed as another argument, it stays a
        // call; the call is the cost only where it repeats on the local the loop keeps in memory.
        Assert.Null(callee.Resolver().Resolve(request with { InLoop = false }));
        Assert.Null(callee.Resolver().Resolve(request with { LocalAddressArguments = [] }));
        Assert.Null(callee.Resolver().Resolve(request with { LocalAddressArguments = [1] }));
        // The loops policy keeps it a call unless inlining frees the local (see the next tests).
        var sized = Callee(ManagedMethodInliningPolicy.Loops);
        Assert.Null(sized.Resolver().Resolve(sized.Request() with { InLoop = true, LocalAddressArguments = [0] }));
        // A reference type's method, or a static one, does not receive a local's address as its instance.
        var reference = Callee(ManagedMethodInliningPolicy.Speed, valueType: false);
        Assert.Null(reference.Resolver().Resolve(reference.Request() with { InLoop = true, LocalAddressArguments = [0] }));
        var isStatic = Callee(ManagedMethodInliningPolicy.Speed, instance: false);
        Assert.Null(isStatic.Resolver().Resolve(isStatic.Request() with { InLoop = true, LocalAddressArguments = [0] }));
    }

    // A value type's instance method whose result is the condition of the caller's loop, called on the address of one of
    // the caller's locals, as a foreach calls MoveNext: the speed policy takes it within 192 IL bytes even where it loops
    // itself, as the hash collections' enumerators skip free entries, under the receiver tier's other rules. A call that
    // is not the loop's condition keeps the receiver tier's forward branches and 128 bytes.
    [Theory]
    [InlineData(ReceiverBodyShape.BackwardBranch, 59, true)]
    [InlineData(ReceiverBodyShape.BackwardBranch, 96, true)]
    [InlineData(ReceiverBodyShape.BackwardBranch, 97, false)]
    [InlineData(ReceiverBodyShape.ThrowHelper, 96, true)]
    [InlineData(ReceiverBodyShape.Straight, 97, false)]
    [InlineData(ReceiverBodyShape.Throws, 59, false)]
    [InlineData(ReceiverBodyShape.Allocates, 59, false)]
    [InlineData(ReceiverBodyShape.Call, 59, false)]
    [InlineData(ReceiverBodyShape.ManyBranches, 59, false)]
    public void ALoopTakesAValueTypesLoopingMethodWhoseResultIsItsCondition(
        ReceiverBodyShape shape, int instructions, bool resolves)
    {
        // Two IL bytes an instruction: 96 instructions are the 192 bytes.
        Fixture Callee(ManagedMethodInliningPolicy policy, bool valueType = true, bool instance = true) =>
            new(byReferenceParameter: false, instance: instance, valueType: valueType,
                instructions: Spaced(ReceiverBody(shape, instructions), 2))
            {
                Policy = policy,
                CalleeShape = shape == ReceiverBodyShape.Call
                    ? (false, ManagedInliningResolver.SmallBodyInstructionLimit + 1, 1)
                    : null,
            };

        var callee = Callee(ManagedMethodInliningPolicy.Speed);
        var request = callee.Request() with { InLoop = true, ConditionsLoop = true, LocalAddressArguments = [0] };
        Assert.Equal(resolves, callee.Resolver().Resolve(request) is not null);
        Assert.Equal(resolves, callee.Resolver().Resolve(request with { Nested = true }) is not null);
        Assert.Null(callee.Resolver().Resolve(request with { Nested = true, SmallOnly = true }));

        // Past the receiver tier's 128 bytes, or looping, it stays a call where its result is not the loop's condition.
        if (shape == ReceiverBodyShape.BackwardBranch || instructions > 64)
        {
            Assert.Null(callee.Resolver().Resolve(request with { ConditionsLoop = false }));
        }
        // Outside a loop, or on an address that is not a local's, it stays a call.
        Assert.Null(callee.Resolver().Resolve(request with { InLoop = false }));
        Assert.Null(callee.Resolver().Resolve(request with { LocalAddressArguments = [] }));
        Assert.Null(callee.Resolver().Resolve(request with { LocalAddressArguments = [1] }));
        // The loops policy keeps it a call unless inlining frees the local.
        var sized = Callee(ManagedMethodInliningPolicy.Loops);
        Assert.Null(sized.Resolver().Resolve(sized.Request() with { InLoop = true, ConditionsLoop = true, LocalAddressArguments = [0] }));
        // A reference type's method, or a static one, does not receive a local's address as its instance.
        var reference = Callee(ManagedMethodInliningPolicy.Speed, valueType: false);
        Assert.Null(reference.Resolver().Resolve(reference.Request() with { InLoop = true, ConditionsLoop = true, LocalAddressArguments = [0] }));
        var isStatic = Callee(ManagedMethodInliningPolicy.Speed, instance: false);
        Assert.Null(isStatic.Resolver().Resolve(isStatic.Request() with { InLoop = true, ConditionsLoop = true, LocalAddressArguments = [0] }));
    }

    // A call that an earlier round exposed takes a value type's method as short as a loop's callee, outside loops too: one
    // that allocates nothing, within the by-reference budget's bytes. The later rounds do not, nor the policy that weighs size.
    [Theory]
    [InlineData(ManagedInliningResolver.LoopBodyInstructionLimit, 1, LeafShape.Straight, true)]
    [InlineData(ManagedInliningResolver.LoopBodyInstructionLimit, 1, LeafShape.Call, true)]
    [InlineData(ManagedInliningResolver.LoopBodyInstructionLimit, 1, LeafShape.BackwardBranch, true)]
    [InlineData(ManagedInliningResolver.LoopBodyInstructionLimit + 1, 1, LeafShape.Straight, false)]
    [InlineData(ManagedInliningResolver.LoopBodyInstructionLimit, 2, LeafShape.Straight, false)]
    [InlineData(ManagedInliningResolver.LoopBodyInstructionLimit, 1, LeafShape.ArrayAllocation, false)]
    public void ANestedCallTakesAShortMethodOfAValueType(int instructions, int bytes, LeafShape shape, bool resolves)
    {
        var callee = Callee();
        var nested = callee.Request() with { Nested = true };

        Assert.Equal(resolves, callee.Resolver().Resolve(nested) is not null);
        Assert.Null(callee.Resolver().Resolve(nested with { SmallOnly = true }));
        Assert.Null(Callee(valueType: false).Resolver().Resolve(Callee(valueType: false).Request() with { Nested = true }));
        Assert.Null(Callee(instance: false).Resolver().Resolve(Callee(instance: false).Request() with { Nested = true }));
        Assert.Null(Callee(policy: ManagedMethodInliningPolicy.Loops).Resolver().Resolve(Callee(policy: ManagedMethodInliningPolicy.Loops).Request() with { Nested = true }));

        Fixture Callee(ManagedMethodInliningPolicy policy = ManagedMethodInliningPolicy.Speed, bool instance = true, bool valueType = true) =>
            new(byReferenceParameter: false, instance: instance, valueType: valueType, instructions: Spaced(LeafBody(shape, instructions), bytes))
            {
                Policy = policy,
                SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
                LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
                LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
            };
    }

    // The loops policy takes such a method, within the same budgets, where inlining frees the local: every address the
    // caller takes of it is the receiver of a call that inlines too, and each callee uses its receiver in place.
    [Theory]
    [InlineData(ReceiverBodyShape.ThrowHelper, 64, true, false, true)]
    [InlineData(ReceiverBodyShape.ThrowHelper, 65, true, false, false)]
    [InlineData(ReceiverBodyShape.ThrowHelper, 96, true, true, true)]
    [InlineData(ReceiverBodyShape.ThrowHelper, 97, true, true, false)]
    [InlineData(ReceiverBodyShape.ThrowHelper, 59, false, false, false)]
    [InlineData(ReceiverBodyShape.BackwardBranch, 59, true, true, true)]
    [InlineData(ReceiverBodyShape.BackwardBranch, 59, true, false, false)]
    [InlineData(ReceiverBodyShape.Allocates, 59, true, true, false)]
    public void UnderTheLoopsPolicyALoopTakesAMethodOfALocalThatInliningFrees(
        ReceiverBodyShape shape, int instructions, bool inLoop, bool conditionsLoop, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: false, instance: true, valueType: true,
            instructions: Spaced(ReceiverBody(shape, instructions), 2))
        {
            Policy = ManagedMethodInliningPolicy.Loops,
        };
        var request = callee.Request() with { InLoop = inLoop, ConditionsLoop = conditionsLoop, LocalAddressArguments = [0] };
        var call = new LocalReceiverCall(request.Call, callee.Target) { InLoop = inLoop, ConditionsLoop = conditionsLoop };

        Assert.Equal(resolves, callee.Resolver().Resolve(request with { ReceiverCalls = new([call]) }) is not null);
        // Another method's call on the local that stays one, outside every loop, keeps the local in memory, and this one a call.
        var other = call with { Method = OtherMethod(callee), InLoop = false, ConditionsLoop = false };
        Assert.Null(callee.Resolver().Resolve(request with { ReceiverCalls = new([call, other]) }));
    }

    // A call outside the loops takes a callee within the budget a loop's call of it on the same local has.
    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Loops, ReceiverBodyShape.ThrowHelper, 59, true, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, ReceiverBodyShape.ThrowHelper, 59, true, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, ReceiverBodyShape.BackwardBranch, 59, true, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, ReceiverBodyShape.BackwardBranch, 59, true, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, ReceiverBodyShape.BackwardBranch, 59, true, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, ReceiverBodyShape.BackwardBranch, 59, true, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Loops, ReceiverBodyShape.ThrowHelper, 59, false, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, ReceiverBodyShape.ThrowHelper, 59, false, false, false)]
    public void ACallAheadOfTheLoopIsTakenWithTheLoopsCallOfTheSameMethod(
        ManagedMethodInliningPolicy policy, ReceiverBodyShape shape, int instructions, bool inLoop, bool conditionsLoop, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: false, instance: true, valueType: true,
            instructions: Spaced(ReceiverBody(shape, instructions), 2))
        {
            Policy = policy,
        };
        var request = callee.Request() with { InLoop = false, ConditionsLoop = false, LocalAddressArguments = [0] };
        var ahead = new LocalReceiverCall(request.Call, callee.Target);
        var second = ahead with { InLoop = inLoop, ConditionsLoop = conditionsLoop };

        Assert.Equal(resolves, callee.Resolver().Resolve(request with { ReceiverCalls = new([ahead, second]) }) is not null);
        // Beside another method's call outside the loops that stays one, and with a loop that calls only that method.
        var other = ahead with { Method = OtherMethod(callee) };
        Assert.Null(callee.Resolver().Resolve(request with { ReceiverCalls = new([ahead, second, other]) }));
        Assert.Null(callee.Resolver().Resolve(request with { ReceiverCalls = new([ahead, other with { InLoop = true, ConditionsLoop = true }]) }));
    }

    // The speed policy leaves the calls on a local to its other rules where no loop makes one of them.
    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Loops, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, true)]
    public void UnderTheSpeedPolicyTheCallsOnALocalAreTakenTogetherWhereALoopMakesOne(
        ManagedMethodInliningPolicy policy, bool inLoop, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: false, instance: true, valueType: true,
            instructions: Spaced(ReceiverBody(ReceiverBodyShape.ThrowHelper, 30), 4))
        {
            Policy = policy,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
        };
        var request = callee.Request() with { InLoop = false, LocalAddressArguments = [0] };
        var ahead = new LocalReceiverCall(request.Call, callee.Target);

        Assert.Equal(resolves, callee.Resolver().Resolve(request with { ReceiverCalls = new([ahead, ahead with { InLoop = inLoop }]) }) is not null);
    }

    private static MethodInstanceModel OtherMethod(Fixture callee) => callee.Target with
    {
        Definition = callee.Target.Definition with { Key = Fixture.OtherKey, Name = "Other" },
    };

    // The local's calls are weighed once, for every one of them, whichever methods they call.
    [Fact]
    public void UnderTheLoopsPolicyEveryCallOnTheLocalGetsTheSameAnswer()
    {
        var callee = new Fixture(byReferenceParameter: false, instance: true, valueType: true,
            instructions: Spaced(ReceiverBody(ReceiverBodyShape.ThrowHelper, 59), 2))
        {
            Policy = ManagedMethodInliningPolicy.Loops,
        };
        var other = OtherMethod(callee);
        var request = callee.Request() with { InLoop = true, LocalAddressArguments = [0] };
        var calls = new LocalReceiverCalls([new(request.Call, callee.Target) { InLoop = true }, new(request.Call, other) { InLoop = true }]);
        var resolver = callee.Resolver();

        Assert.NotNull(resolver.Resolve(request with { ReceiverCalls = calls }));
        Assert.True(calls.Inlinable);
        Assert.NotNull(resolver.Resolve(request with { ReceiverCalls = calls }));
    }

    // A call on the local inside a copy of its own callee stays a call, so inlining the others would not free the local.
    [Fact]
    public void UnderTheLoopsPolicyARecursiveCallOnTheLocalKeepsItInMemory()
    {
        var callee = new Fixture(byReferenceParameter: false, instance: true, valueType: true,
            instructions: Spaced(ReceiverBody(ReceiverBodyShape.ThrowHelper, 59), 2))
        {
            Policy = ManagedMethodInliningPolicy.Loops,
        };
        var other = OtherMethod(callee);
        var request = callee.Request() with { InLoop = true, LocalAddressArguments = [0] };
        var recursive = request.Call with { InlinedFrom = new InlineChain(other.CanonicalName, null) };
        var calls = new LocalReceiverCalls([new(request.Call, callee.Target) { InLoop = true }, new(recursive, other) { InLoop = true }]);

        Assert.Null(callee.Resolver().Resolve(request with { ReceiverCalls = calls }));
        Assert.False(calls.Inlinable);
    }

    // Under the loops policy a call an earlier inline exposed takes no small callee that allocates.
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void UnderTheLoopsPolicyAnExposedCallInALoopTakesNoSmallCalleeThatAllocates(bool nested, bool allocates, bool resolves)
    {
        CilInstruction[] body =
        [
            new(0, 1, allocates ? CilOperation.NewArray : CilOperation.Nop, new CilOperand.None()),
            .. Enumerable.Range(1, 11).Select(static offset => new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None())),
            new(12, 13, CilOperation.Return, new CilOperand.None()),
        ];
        var callee = new Fixture(byReferenceParameter: false, instructions: Spaced([.. body], 2))
        {
            Policy = ManagedMethodInliningPolicy.Loops,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request() with { InLoop = true, Nested = nested }) is not null);
    }

    // A callee whose body refers to something missing stays a call, so its own analysis reports it.
    [Fact]
    public void ACalleeWhoseBodyCannotBeReadStaysACall()
    {
        var callee = new Fixture(aggressive: true) { Unreadable = true };

        Assert.Null(callee.Resolver().Resolve(callee.Request()));
    }

    // A method that passes its receiver on would pass the local's address in its place.
    [Fact]
    public void UnderTheLoopsPolicyAMethodThatPassesItsReceiverOnStaysACall()
    {
        var callee = new Fixture(byReferenceParameter: false, instance: true, valueType: true,
            instructions:
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)), new(1, 2, CilOperation.Pop, new CilOperand.None()),
                .. ReceiverBody(ReceiverBodyShape.Straight, 59).Select(static instruction => instruction with
                {
                    Offset = instruction.Offset + 2,
                    NextOffset = instruction.NextOffset + 2,
                    Operand = instruction.Operand is CilOperand.BranchTarget target ? new CilOperand.BranchTarget(target.Offset + 2) : instruction.Operand,
                }),
            ])
        {
            Policy = ManagedMethodInliningPolicy.Loops,
        };
        var request = callee.Request() with { InLoop = true, LocalAddressArguments = [0] };

        Assert.Null(callee.Resolver().Resolve(request with { ReceiverCalls = new([new(request.Call, callee.Target) { InLoop = true }]) }));
    }

    // Counts every instruction, including the final return. Each shape starts with a forward branch over its failed
    // path, as a check does.
    private static ImmutableArray<CilInstruction> ReceiverBody(ReceiverBodyShape shape, int count)
    {
        var assembly = new AssemblyIdentity("InliningTests");
        var exception = new CilOperand.MethodInstance(new(
            new(new(assembly, 0x06000009), new(assembly, 0x02000002), ".ctor", false,
                MethodSignatureModel.Create(CliValueKind.Void), 1),
            CliTypeIdentity.Named(assembly, "", "Reference", false), [],
            MethodSignatureModel.Create(CliValueKind.Void)));
        CilOperand Skip(int length) => new CilOperand.BranchTarget(length);
        CilInstruction[] head = shape switch
        {
            ReceiverBodyShape.ThrowHelper =>
            [
                new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(1, 2, CilOperation.BranchIfTrue, Skip(5)),
                // What NonReturningCallRewriter leaves after a call that never returns.
                new(2, 3, CilOperation.Call, new CilOperand.Entity(new(assembly, 0x06000002))),
                new(3, 4, CilOperation.LoadNull, new CilOperand.None()),
                new(4, 5, CilOperation.Throw, new CilOperand.NeverRuns()),
            ],
            ReceiverBodyShape.Straight =>
            [
                new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(1, 2, CilOperation.BranchIfTrue, Skip(2)),
            ],
            ReceiverBodyShape.Throws =>
            [
                new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(1, 2, CilOperation.BranchIfTrue, Skip(4)),
                new(2, 3, CilOperation.NewObject, exception),
                new(3, 4, CilOperation.Throw, new CilOperand.None()),
            ],
            ReceiverBodyShape.BackwardBranch =>
            [
                new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(1, 2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
            ],
            ReceiverBodyShape.Allocates =>
            [
                new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                new(1, 2, CilOperation.NewArray, new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4))),
                new(2, 3, CilOperation.Pop, new CilOperand.None()),
            ],
            ReceiverBodyShape.Call =>
            [
                new(0, 1, CilOperation.Call, new CilOperand.None()),
                new(1, 2, CilOperation.Pop, new CilOperand.None()),
            ],
            _ => [.. Enumerable.Range(0, ManagedInliningResolver.LoopBodyBranchLimit + 1).SelectMany(index =>
                new CilInstruction[]
                {
                    new(2 * index, 2 * index + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                    new(2 * index + 1, 2 * index + 2, CilOperation.BranchIfTrue, Skip(2 * index + 2)),
                })],
        };
        return
        [
            .. head,
            // A loop of a few instructions and nops would be a short one, which is taken anywhere.
            .. Enumerable.Range(head.Length, count - 1 - head.Length).Select(index => shape == ReceiverBodyShape.BackwardBranch
                ? new CilInstruction(index, index + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(index))
                : new CilInstruction(index, index + 1, CilOperation.Nop, new CilOperand.None())),
            new(count - 1, count, CilOperation.Return, new CilOperand.None()),
        ];
    }

    [Fact]
    public void ALocalsAddressDoesNotMakeAnInstanceOrByValueCalleeAPriorityCandidate()
    {
        var byValue = new Fixture(byReferenceParameter: false,
            instructions: LeafBody(LeafShape.ManyBranches, ManagedInliningResolver.ByReferenceBodyILBytes + 1));
        var instance = new Fixture(instance: true, callOperation: CilOperation.Call,
            instructions: LeafBody(LeafShape.ManyBranches, ManagedInliningResolver.ByReferenceBodyILBytes + 1));

        Assert.Null(byValue.Resolver().Resolve(byValue.Request() with { LocalAddressArguments = [0] }));
        Assert.Null(instance.Resolver().Resolve(instance.Request() with { LocalAddressArguments = [0] }));
        // Nor in a loop.
        Assert.Null(byValue.Resolver().Resolve(byValue.Request() with { LocalAddressArguments = [0], InLoop = true }));
        Assert.Null(instance.Resolver().Resolve(instance.Request() with { LocalAddressArguments = [0], InLoop = true }));
    }

    [Theory]
    [InlineData(false, 3, true)]
    [InlineData(false, ManagedInliningResolver.SmallBodyInstructionLimit + 1, false)]
    [InlineData(true, ManagedInliningResolver.SmallBodyInstructionLimit + 1, true)]
    [InlineData(false, ManagedInliningResolver.ByReferenceBodyILBytes + 1, false)]
    public void AWrapperOfALargeByReferenceCalleeIsSmallOnlyWhenTheCalleeAsksToBeInlined(
        bool aggressive, int calleeInstructions, bool resolves)
    {
        // A three-instruction wrapper that takes its argument by value passes it by reference to a callee, as
        // decimal.Round(decimal, int, MidpointRounding) does to its private overload. The callee is a priority
        // candidate within the by-reference budget, but the next round takes it only when it asks to be inlined:
        // then the wrapper composes; otherwise it is as large as the callee. A small callee composes as any small
        // callee does. Past the budget the wrapper's own body still takes the callee, since the call passes the address
        // of the wrapper's argument, so the wrapper is not small either. The call is in the caller's own body and in a
        // loop, where only the size tiers decide.
        var fixture = new Fixture(byReferenceParameter: false, instructions:
        [
            new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            new(1, 2, CilOperation.Call, new CilOperand.None()),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CalleeShape = (aggressive, calleeInstructions, 1),
            CalleeByReference = true,
            EntryStacks = new Dictionary<int, ImmutableArray<CliValueKind>>
            {
                [0] = [],
                [1] = [CliValueKind.ManagedAddress],
                [2] = [CliValueKind.I4],
            }.ToImmutableDictionary(),
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request() with { InLoop = true }) is not null);
    }

    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Speed, "argument address", false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, "static field address", true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, "argument address in a loop", true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, "argument address before a join", false)]
    [InlineData(ManagedMethodInliningPolicy.Loops, "argument address", true)]
    public void AWrapperWhoseOwnBodyTakesAByReferenceCalleePastTheBudgetIsNotSmall(
        ManagedMethodInliningPolicy policy, string argument, bool resolves)
    {
        // A wrapper passes a by-reference callee past the priority tier's budget, as a benchmark's TryGetArray passes
        // MemoryMarshal.TryGetArray the address of its out local. Under the speed policy the wrapper's own body takes
        // that callee where the call, outside the wrapper's loops, passes the address of one of its locals or
        // arguments, and a later round would leave it a call, so the wrapper is not small; the call is in the caller's
        // own body and in a loop, where only the size tiers decide. An address the wrapper does not own (a static
        // field's), a call in the wrapper's loop to a callee that loads nothing in a loop of its own, and the loop
        // policy, which takes no callee for a local's address, leave the wrapper small. An address pushed before a
        // conditional's join, which the call alone takes past it, is the argument's as well.
        var held = argument == "static field address";
        var loop = argument == "argument address in a loop";
        var joined = argument == "argument address before a join";
        var address = held
            ? new CilInstruction(0, 1, CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(new(new AssemblyIdentity("InliningTests"), 0x04000001)))
            : new CilInstruction(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0));
        ImmutableArray<CilInstruction> instructions = joined
            ?
            [
                address,
                new(1, 2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                new(2, 3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
                new(3, 4, CilOperation.Nop, new CilOperand.None()),
                new(4, 5, CilOperation.Call, new CilOperand.None()),
                new(5, 6, CilOperation.Return, new CilOperand.None()),
            ]
            : loop
            ?
            [
                address,
                new(1, 2, CilOperation.Call, new CilOperand.None()),
                new(2, 3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
                new(3, 4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(4, 5, CilOperation.Return, new CilOperand.None()),
            ]
            :
            [
                address,
                new(1, 2, CilOperation.Call, new CilOperand.None()),
                new(2, 3, CilOperation.Return, new CilOperand.None()),
            ];
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [CliValueKind.ManagedAddress],
            [2] = [CliValueKind.I4],
        };
        if (loop)
        {
            stacks[3] = [];
            stacks[4] = [CliValueKind.I4];
        }
        if (joined)
        {
            stacks[2] = [CliValueKind.ManagedAddress, CliValueKind.I4];
            stacks[3] = [CliValueKind.ManagedAddress];
            stacks[4] = [CliValueKind.ManagedAddress];
            stacks[5] = [CliValueKind.I4];
        }
        var fixture = new Fixture(byReferenceParameter: false, instructions: instructions)
        {
            JoinedAddresses = joined
                ? new JoinedLocalAddressesFactory(new GivenOrigins(new(
                    [[], [], [], [], [0], []],
                    ImmutableDictionary<int, ImmutableHashSet<int>>.Empty.Add(0, [4]),
                    new HashSet<int>())))
                : NoAddresses,
            Policy = policy,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CalleeShape = (false, ManagedInliningResolver.ByReferenceBodyILBytes + 1, 1),
            CalleeByReference = true,
            EntryStacks = stacks.ToImmutableDictionary(),
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request() with { InLoop = true }) is not null);
    }

    [Theory]
    [InlineData(ManagedInliningResolver.SmallBodyInstructionLimit, true)]
    [InlineData(ManagedInliningResolver.SmallBodyInstructionLimit + 1, false)]
    [InlineData(ManagedInliningResolver.ComposedBodyInstructionLimit - 3, false)]
    [InlineData(ManagedInliningResolver.ByReferenceBodyILBytes, false)]
    [InlineData(ManagedInliningResolver.ByReferenceBodyILBytes + 1, true)]
    public void ANestedCallTakesAWrapperOfAByReferenceCalleeOnlyWhenTheCalleeIsSmallOrPastTheBudget(
        int calleeInstructions, bool resolves)
    {
        // The wrapper and its callee both take an argument by reference. The priority tier composes a callee within
        // its budget but larger than a small one, which makes the three-instruction wrapper that much larger. A nested
        // call takes only a wrapper that is small by itself, as the later rounds leave such a callee a call (a call in
        // the caller's own body takes the wrapper as a priority candidate). Past the budget the callee stays a call, and
        // the wrapper stays small.
        var fixture = new Fixture(instructions:
        [
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(1, 2, CilOperation.Call, new CilOperand.None()),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CalleeShape = (false, calleeInstructions, 1),
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request() with { Nested = true }) is not null);
    }

    [Fact]
    public void ExaminesEachCalleeOnceAndRejectsLargeBodies()
    {
        var fixture = new Fixture(byReferenceParameter: false) { SmallBodyLimit = 1 };
        var resolver = fixture.Resolver();

        Assert.Null(resolver.Resolve(fixture.Request()));
        Assert.Null(resolver.Resolve(fixture.Request()));
        Assert.Equal(1, fixture.SpecializerCalls);
    }

    // A body a builder laid out anew, as an async method's is, numbers its instructions by place: those it made from no
    // IL (here twenty) count nothing, as .NET's JIT makes its own, and the rest span the IL they came from (two bytes),
    // not the distance from their IL offsets to their places.
    [Fact]
    public void ABodyLaidOutAnewMeasuresTheILItCameFrom()
    {
        var made = Enumerable.Range(0, 10).SelectMany(static pair => new CilInstruction[]
        {
            new(pair * 2, pair * 2 + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(pair * 2 + 1, pair * 2 + 2, CilOperation.Pop, new CilOperand.None()),
        });
        var fixture = new Fixture(instructions:
        [
            .. made,
            new(20, 21, CilOperation.LoadArgument, new CilOperand.Index(0)) { OriginalOffset = 0 },
            new(21, 22, CilOperation.Return, new CilOperand.None()) { OriginalOffset = 1 },
        ]);

        Assert.Equal(2, fixture.Resolver().Resolve(fixture.Request())?.ILBytes);
    }

    // The decoder numbers by IL offset, and an instruction it expanded into several (a call a feature switch decides,
    // into pops of its arguments and a constant) spans the whole IL instruction: one byte and five here.
    [Fact]
    public void ADecodedBodyMeasuresAnExpandedInstructionWhole()
    {
        var fixture = new Fixture(instructions:
        [
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(1, 2, CilOperation.Pop, new CilOperand.None()),
            new(2, 6, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)) { OriginalOffset = 1 },
            new(6, 7, CilOperation.Pop, new CilOperand.None()),
            new(7, 8, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(8, 9, CilOperation.Return, new CilOperand.None()),
        ]);

        Assert.Equal(9, fixture.Resolver().Resolve(fixture.Request())?.ILBytes);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    [InlineData(8, false)]
    [InlineData(9, false)]
    [InlineData(10, false)]
    [InlineData(11, false)]
    public void ResolvesAVirtualCallOnlyWhenTheCalleeDereferencesItsReceiverFirst(int shape, bool resolves)
    {
        static CilInstruction Load(int offset, int argument) => new(offset, offset + 1, CilOperation.LoadArgument, new CilOperand.Index(argument));
        var field = new CilOperand.Entity(new(new AssemblyIdentity("InliningTests"), 0x04000001));
        ImmutableArray<CilInstruction> body = shape switch
        {
            0 => [Load(0, 0), new(1, 2, CilOperation.LoadField, field), new(2, 3, CilOperation.Pop, new CilOperand.None()), new(3, 4, CilOperation.Return, new CilOperand.None())],
            1 => [Load(0, 0), Load(1, 1), new(2, 3, CilOperation.StoreField, field), new(3, 4, CilOperation.Return, new CilOperand.None())],
            2 => [Load(0, 0), new(1, 2, CilOperation.LoadNull, new CilOperand.None()), new(2, 3, CilOperation.StoreField, field), new(3, 4, CilOperation.Return, new CilOperand.None())],
            3 => [Load(0, 1), Load(1, 0), new(2, 3, CilOperation.LoadField, field), new(3, 4, CilOperation.Return, new CilOperand.None())],
            4 => [Load(0, 0), Load(1, 1), new(2, 3, CilOperation.Add, new CilOperand.None()), new(3, 4, CilOperation.Return, new CilOperand.None())],
            5 => [Load(0, 0), Load(1, 1), new(2, 3, CilOperation.Pop, new CilOperand.None()), new(3, 4, CilOperation.Pop, new CilOperand.None()), new(4, 5, CilOperation.Return, new CilOperand.None())],
            // this._count += value
            6 => [Load(0, 0), Load(1, 0), new(2, 3, CilOperation.LoadField, field), Load(3, 1), new(4, 5, CilOperation.Add, new CilOperand.None()),
                new(5, 6, CilOperation.StoreField, field), new(6, 7, CilOperation.Return, new CilOperand.None())],
            7 => [Load(0, 0), Load(1, 1), new(2, 3, CilOperation.LoadField, field), new(3, 4, CilOperation.Return, new CilOperand.None())],
            8 => [Load(0, 1), Load(1, 0), new(2, 3, CilOperation.StoreField, field), new(3, 4, CilOperation.Return, new CilOperand.None())],
            // The dereferenced object is a constant, or an argument load without an index.
            10 => [new(0, 1, CilOperation.LoadNull, new CilOperand.None()), new(1, 2, CilOperation.LoadField, field), new(2, 3, CilOperation.Return, new CilOperand.None())],
            11 => [new(0, 1, CilOperation.LoadArgument, new CilOperand.None()), new(1, 2, CilOperation.LoadField, field), new(2, 3, CilOperation.Return, new CilOperand.None())],
            _ => [new(0, 1, CilOperation.StoreField, field), new(1, 2, CilOperation.Return, new CilOperand.None())],
        };
        var fixture = new Fixture(byReferenceParameter: false, callOperation: CilOperation.CallVirtual, instance: true, instructions: body)
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request()) is not null);
    }

    // Only the methods the call itself was inlined through count: another method on its chain, or the target inlined at
    // another call of the caller, is no reason to keep it a call.
    [Fact]
    public void InlinesACallWhoseChainLacksTheTarget()
    {
        var fixture = new Fixture { CallChain = new InlineChain("Other", new InlineChain("Outer", null)) };

        Assert.Equal(fixture.Target, fixture.Resolver().Resolve(fixture.Request())?.Method);
    }

    // The speed policy inlines a small method into itself twice: at its own recursive calls, or at those that came with a
    // copy of its body inside another method. The second copy's own recursive call stays, as every one does under the
    // other policies and where only the callee's shape, not its size, makes it a candidate.
    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 0, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 1, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, false, 2, true, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 2, true, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, false, 3, true, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, 0, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, false, 1, false, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, false, 0, false, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, true, 0, true, false)]
    [InlineData(ManagedMethodInliningPolicy.Loops, false, 1, true, false)]
    [InlineData(ManagedMethodInliningPolicy.Loops, false, 0, true, true)]
    public void ASmallRecursiveMethodIsInlinedIntoItselfTwice(
        ManagedMethodInliningPolicy policy, bool callsItself, int onChain, bool small, bool resolves)
    {
        var target = new Fixture().Target.CanonicalName;
        InlineChain? chain = null;
        for (var copy = 0; copy < onChain; copy++)
        {
            chain = new InlineChain(target, chain);
        }
        var fixture = new Fixture
        {
            Policy = policy,
            SmallBodyLimit = small ? ManagedInliningResolver.SmallBodyInstructionLimit : 0,
            CallerOf = callsItself ? static method => method : null,
            CallChain = chain,
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request()) is not null);
    }

    // A method that calls itself in tail position is to become a loop, so none of its calls of itself is inlined, in its
    // own body or in the copy another method holds. A call from elsewhere is.
    [Theory]
    [InlineData(true, 0, false)]
    [InlineData(false, 1, false)]
    [InlineData(false, 0, true)]
    public void AMethodThatTailCallsItselfIsNotInlinedIntoItself(bool callsItself, int onChain, bool resolves)
    {
        var fixture = new Fixture
        {
            Policy = ManagedMethodInliningPolicy.Speed,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CallerOf = callsItself ? static method => method : null,
            CallChain = onChain == 0 ? null : new InlineChain(new Fixture().Target.CanonicalName, null),
            TailCalls = [1],
        };

        Assert.Equal(resolves, fixture.Resolver().Resolve(fixture.Request()) is not null);
    }

    // Methods that call each other are inlined once round the cycle: a call back to one of them stays, whether the cycle
    // starts at the method being compiled or was inlined into another.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACallBackRoundACycleStays(bool callsItself)
    {
        var target = new Fixture().Target.CanonicalName;
        var fixture = new Fixture
        {
            Policy = ManagedMethodInliningPolicy.Speed,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            CallerOf = callsItself ? static method => method : null,
            CallChain = new InlineChain("Between", callsItself ? null : new InlineChain(target, null)),
        };

        Assert.Null(fixture.Resolver().Resolve(fixture.Request()));
    }

    [Fact]
    public void RejectsInvalidConstructionAndRequest()
    {
        var fixture = new Fixture();

        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            null!, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, null!, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, null!, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, null!, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, null!, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, null!, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, null!, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, null!, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, null!, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, null!, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, null!, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, null!, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, null!, Checks, 0, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, null!, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, (ManagedMethodInliningPolicy)255, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, -1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManagedInliningResolver(
            fixture, fixture, fixture, fixture, ManagedMethodInliningPolicy.Speed, fixture, fixture, NoAddresses, Copies, NoTailCalls, Handled, InPlace, Addresses, Dereferences, Checks, 0, 0, 0, leafBodyILBytes: -1));
        Assert.Throws<ArgumentNullException>(() => fixture.Resolver().Resolve(null!));
    }

    // A short loop that calls nothing is taken outside loops too, and where an earlier round exposed its call. The later
    // rounds do not take it, nor the policy that weighs size.
    [Theory]
    [InlineData(LeafShape.BackwardBranch, ManagedInliningResolver.ShortLoopInstructionLimit, true)]
    [InlineData(LeafShape.BackwardBranch, ManagedInliningResolver.ShortLoopInstructionLimit + 1, false)]
    [InlineData(LeafShape.ForwardBranch, ManagedInliningResolver.ShortLoopInstructionLimit, false)]
    [InlineData(LeafShape.Straight, ManagedInliningResolver.ShortLoopInstructionLimit, false)]
    public void AShortLoopIsTakenAnywhere(LeafShape shape, int instructions, bool resolves)
    {
        var request = Callee().Request();

        Assert.Equal(resolves, Callee().Resolver().Resolve(request) is not null);
        Assert.Equal(resolves, Callee().Resolver().Resolve(request with { Nested = true }) is not null);
        Assert.Null(Callee().Resolver().Resolve(request with { Nested = true, SmallOnly = true }));
        Assert.Null(Callee(ManagedMethodInliningPolicy.Loops).Resolver().Resolve(request));

        Fixture Callee(ManagedMethodInliningPolicy policy = ManagedMethodInliningPolicy.Speed) =>
            new(byReferenceParameter: false, instructions: LeafBody(shape, instructions))
            {
                Policy = policy,
                SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
                LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
                LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
            };
    }

    // A loop that stores numbers of four or eight bytes may run as vectors in its own method, and keeps it.
    [Theory]
    [InlineData(CilOperation.StoreArrayElement, "i4", CliValueKind.I4, false)]
    [InlineData(CilOperation.StoreArrayElement, "f8", CliValueKind.F8, false)]
    [InlineData(CilOperation.StoreObject, "u8", CliValueKind.I8, false)]
    [InlineData(CilOperation.StoreArrayElement, "u1", CliValueKind.I4, true)]
    [InlineData(CilOperation.StoreObject, "u2", CliValueKind.I4, true)]
    [InlineData(CilOperation.LoadArrayElement, "i4", CliValueKind.I4, true)]
    public void AShortLoopThatMayRunAsVectorsKeepsItsMethod(object operation, string element, CliValueKind kind, bool resolves)
    {
        var body = LeafBody(LeafShape.BackwardBranch, ManagedInliningResolver.ShortLoopInstructionLimit);
        var callee = new Fixture(byReferenceParameter: false, instructions:
        [
            body[0],
            body[1] with
            {
                Operation = (CilOperation)operation,
                Operand = new CilOperand.TypeIdentity(CliTypeIdentity.Primitive(element, kind)),
            },
            .. body.Skip(2),
        ])
        {
            Policy = ManagedMethodInliningPolicy.Speed,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request()) is not null);
    }

    [Theory]
    [InlineData(LeafShape.Straight, 17, true)]
    [InlineData(LeafShape.Straight, 32, true)]
    [InlineData(LeafShape.Straight, 33, false)]
    // A branch inside the caller's loop can hide that loop from bounds-check elimination.
    [InlineData(LeafShape.ForwardBranch, 17, false)]
    [InlineData(LeafShape.BackwardBranch, ManagedInliningResolver.ShortLoopInstructionLimit + 1, false)]
    [InlineData(LeafShape.Call, 17, false)]
    [InlineData(LeafShape.ArrayAllocation, 17, false)]
    [InlineData(LeafShape.ObjectAllocation, 17, false)]
    // Without a branch the throw is unconditional: a throw helper stays a call.
    [InlineData(LeafShape.ThrownException, 17, false)]
    public void InlinesLeafCalleesLargerThanTheSmallLimit(LeafShape shape, int instructions, bool resolves)
    {
        // A scalar static callee is no priority candidate, so only the leaf tier can take it.
        var leaf = new Fixture(byReferenceParameter: false, instructions: LeafBody(shape, instructions))
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
        };

        var inLoop = leaf.Request() with { InLoop = true };
        Assert.Equal(resolves, leaf.Resolver().Resolve(inLoop) is not null);
        Assert.Equal(resolves, leaf.Resolver().Resolve(inLoop with { Nested = true }) is not null);
        // Called once, the leaf only adds register pressure to the rest of its caller.
        Assert.Null(leaf.Resolver().Resolve(leaf.Request()));
        var withoutLeafTier = new Fixture(byReferenceParameter: false, instructions: LeafBody(shape, instructions))
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };
        Assert.Null(withoutLeafTier.Resolver().Resolve(withoutLeafTier.Request() with { InLoop = true }));
    }

    // An operator returning new Complex(...) constructs its result in place;
    // with a constructor the next round inlines, it is still a leaf.
    [Theory]
    [InlineData(ManagedInliningResolver.SmallBodyInstructionLimit, true)]
    [InlineData(ManagedInliningResolver.SmallBodyInstructionLimit + 1, false)]
    public void ALeafMayConstructAValueWhoseConstructorTheNextRoundInlines(int constructorInstructions, bool resolves)
    {
        var leaf = new Fixture(byReferenceParameter: false, instructions: LeafBody(LeafShape.ValueConstruction, 17))
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            CalleeShape = (false, constructorInstructions, 1),
        };

        Assert.Equal(resolves, leaf.Resolver().Resolve(leaf.Request() with { InLoop = true }) is not null);
    }

    [Theory]
    // Inside a loop, a callee larger than what Binaryen's inliner takes may branch forward.
    [InlineData(LeafShape.ForwardBranch, ManagedInliningResolver.LinkerInlinedInstructionLimit + 1, true)]
    [InlineData(LeafShape.ForwardBranch, ManagedInliningResolver.LoopBodyInstructionLimit, true)]
    [InlineData(LeafShape.ForwardBranch, ManagedInliningResolver.LoopBodyInstructionLimit + 1, false)]
    [InlineData(LeafShape.Straight, 40, true)]
    // A smaller one is left to it.
    [InlineData(LeafShape.ForwardBranch, ManagedInliningResolver.LinkerInlinedInstructionLimit, false)]
    [InlineData(LeafShape.ManyBranches, 40, false)]
    [InlineData(LeafShape.BackwardBranch, 40, false)]
    [InlineData(LeafShape.ArrayAllocation, 40, false)]
    [InlineData(LeafShape.ObjectAllocation, 40, false)]
    [InlineData(LeafShape.ThrownException, 40, false)]
    public void InlinesBranchingCalleesWithinTheLoopBodySize(LeafShape shape, int instructions, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: false, instructions: LeafBody(shape, instructions))
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

        var inLoop = callee.Request() with { InLoop = true };
        Assert.Equal(resolves, callee.Resolver().Resolve(inLoop) is not null);
        // Called once, the callee would only add code to the rest of its caller.
        Assert.Null(callee.Resolver().Resolve(callee.Request()));
        var withoutLoopBodyTier = new Fixture(byReferenceParameter: false, instructions: LeafBody(shape, instructions))
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
        };
        Assert.Null(withoutLoopBodyTier.Resolver().Resolve(withoutLoopBodyTier.Request() with { InLoop = true }));
    }

    // A value type's instance method reads and writes its instance through an address, so a call of it anywhere keeps the
    // instance in memory: under the speed policy it is taken as a static method with a by-reference argument is.
    [Theory]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, ManagedInliningResolver.ByReferenceBodyILBytes, true)]
    [InlineData(ManagedMethodInliningPolicy.Speed, true, ManagedInliningResolver.ByReferenceBodyILBytes + 1, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, false, ManagedInliningResolver.ByReferenceBodyILBytes, false)]
    [InlineData(ManagedMethodInliningPolicy.Loops, true, ManagedInliningResolver.ByReferenceBodyILBytes, false)]
    public void AValueTypesInstanceMethodInlinesAnywhereWithinTheByReferenceBudget(
        ManagedMethodInliningPolicy policy, bool valueType, int instructions, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: false, instance: true, valueType: valueType,
            instructions: LeafBody(LeafShape.ManyBranches, instructions))
        {
            Policy = policy,
        };

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request()) is not null);
    }

    public enum CopyArguments
    {
        OfTheMethod,
        OfTheMethodSecond,
        OfAnother,
        NoDelegate,
        NoneKnown,
    }

    [Theory]
    // A sort's copy for one comparison calls it from its loops, however small the comparison is.
    [InlineData(CopyArguments.OfTheMethod, LeafShape.ForwardBranch, ManagedInliningResolver.SmallBodyInstructionLimit + 1, true)]
    [InlineData(CopyArguments.OfTheMethodSecond, LeafShape.ForwardBranch, ManagedInliningResolver.LinkerInlinedInstructionLimit, true)]
    [InlineData(CopyArguments.OfTheMethod, LeafShape.ValueConstruction, 24, true)]
    [InlineData(CopyArguments.OfTheMethod, LeafShape.ForwardBranch, ManagedInliningResolver.LoopBodyInstructionLimit, true)]
    [InlineData(CopyArguments.OfTheMethod, LeafShape.ForwardBranch, ManagedInliningResolver.LoopBodyInstructionLimit + 1, false)]
    [InlineData(CopyArguments.OfTheMethod, LeafShape.BackwardBranch, ManagedInliningResolver.ShortLoopInstructionLimit + 1, false)]
    [InlineData(CopyArguments.OfTheMethod, LeafShape.ObjectAllocation, 24, false)]
    [InlineData(CopyArguments.OfAnother, LeafShape.ForwardBranch, ManagedInliningResolver.LinkerInlinedInstructionLimit, false)]
    [InlineData(CopyArguments.NoDelegate, LeafShape.ForwardBranch, ManagedInliningResolver.LinkerInlinedInstructionLimit, false)]
    [InlineData(CopyArguments.NoneKnown, LeafShape.ForwardBranch, ManagedInliningResolver.LinkerInlinedInstructionLimit, false)]
    public void ALoopTakesTheMethodOfTheDelegateItsCopyWasMadeFor(CopyArguments known, LeafShape shape, int instructions, bool resolves)
    {
        foreach (var policy in new[] { ManagedMethodInliningPolicy.Speed, ManagedMethodInliningPolicy.Loops })
        {
            var callee = new Fixture(byReferenceParameter: false, instructions: LeafBody(shape, instructions))
            {
                Policy = policy,
                SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
                LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
                LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
                CalleeShape = (false, ManagedInliningResolver.SmallBodyInstructionLimit, 1),
            };
            var request = callee.Request();
            var type = CliTypeIdentity.Named(new("InliningTests"), "", "Comparison", false);
            var of = new KnownDelegateObject(type, callee.Target);
            var another = new KnownDelegateObject(type, request.Caller);
            KnownArgument[] arguments = known switch
            {
                CopyArguments.OfTheMethod => [new(1, of)],
                CopyArguments.OfTheMethodSecond => [new(0, another), new(1, of)],
                CopyArguments.OfAnother => [new(1, another)],
                CopyArguments.NoDelegate => [new(1, new KnownInt32(1))],
                _ => [],
            };
            if (arguments.Length != 0) request = request with { Caller = request.Caller with { KnownArguments = KnownArgumentSet.Of(arguments) } };

            Assert.Equal(resolves, callee.Resolver().Resolve(request with { InLoop = true }) is not null);
            Assert.Null(callee.Resolver().Resolve(request));
        }
    }

    [Theory]
    // Inside a loop a straight-line leaf inlines within the JIT's 128 IL bytes as well as within the leaf's
    // instruction count, as a pixel helper of 58 instructions in 112 bytes does. Past both it is a loop body
    // within that tier's size, or stays a call.
    [InlineData(58, 2, true, true)]
    [InlineData(64, 2, true, true)]
    [InlineData(65, 2, false, false)]
    [InlineData(33, 4, false, true)]
    [InlineData(58, 3, false, false)]
    public void AStraightLineLeafInlinesInsideALoopWithinTheJitsILBudget(int instructions, int bytesPerInstruction,
        bool leaf, bool resolves)
    {
        foreach (var policy in new[] { ManagedMethodInliningPolicy.Speed, ManagedMethodInliningPolicy.Loops })
        {
            Fixture Callee(bool loopBodyTier) => new(byReferenceParameter: false,
                instructions: Spaced(LeafBody(LeafShape.Straight, instructions), bytesPerInstruction))
            {
                Policy = policy,
                SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
                LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
                LoopBodyLimit = loopBodyTier ? ManagedInliningResolver.LoopBodyInstructionLimit : 0,
                LeafBodyILBytes = ManagedInliningResolver.LeafBodyILBytes,
            };

            var callee = Callee(loopBodyTier: true);
            Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request() with { InLoop = true }) is not null);
            Assert.Null(callee.Resolver().Resolve(callee.Request()));
            var leafOnly = Callee(loopBodyTier: false);
            Assert.Equal(leaf, leafOnly.Resolver().Resolve(leafOnly.Request() with { InLoop = true }) is not null);
        }
    }

    // Spreads a body's instructions over the given number of IL bytes each, as their source offsets record.
    private static ImmutableArray<CilInstruction> Spaced(ImmutableArray<CilInstruction> body, int bytesPerInstruction) =>
        [.. body.Select(instruction => instruction with { OriginalOffset = instruction.Offset * bytesPerInstruction })];

    [Theory]
    // A call the next round inlines leaves the loop without a call of its own.
    [InlineData(true, 40, true)]
    [InlineData(false, ManagedInliningResolver.SmallBodyInstructionLimit, true)]
    [InlineData(false, ManagedInliningResolver.SmallBodyInstructionLimit + 1, false)]
    public void ALoopBodyCallsOnlyWhatTheNextRoundInlines(bool aggressive, int calleeInstructions, bool resolves)
    {
        var caller = new Fixture(byReferenceParameter: false, instructions: LeafBody(LeafShape.Call, 40))
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
            CalleeShape = (aggressive, calleeInstructions, 1),
        };

        Assert.Equal(resolves, caller.Resolver().Resolve(caller.Request() with { InLoop = true }) is not null);
    }

    [Theory]
    // The next round inlines a small intrinsic that allocates, as it does an aggressive callee; a small callee
    // that allocates and asks for nothing stays a call.
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ALoopBodyMayCallASmallIntrinsicThatAllocates(bool intrinsic, bool resolves)
    {
        var caller = new Fixture(byReferenceParameter: false, instructions: LeafBody(LeafShape.Call, 40))
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
            CalleeShape = (false, 4, 1),
            CalleeIntrinsic = intrinsic,
            CalleeAllocates = true,
        };

        Assert.Equal(resolves, caller.Resolver().Resolve(caller.Request() with { InLoop = true }) is not null);
    }

    // The JIT's always-inline size: under the loops policy a callee of at most 16 IL bytes inlines outside a loop too,
    // as at any call site, unless it allocates or throws; a larger one waits for a loop.
    [Theory]
    [InlineData(LeafShape.Straight, 8, true)]
    [InlineData(LeafShape.Straight, 16, true)]
    [InlineData(LeafShape.Straight, 17, false)]
    [InlineData(LeafShape.ForwardBranch, 12, true)]
    [InlineData(LeafShape.ThrownException, 8, false)]
    [InlineData(LeafShape.ObjectAllocation, 8, false)]
    public void UnderTheLoopsPolicyACalleeOfTheAlwaysInlineSizeInlinesAnywhere(LeafShape shape, int instructions, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: false, instructions: LeafBody(shape, instructions))
        {
            Policy = ManagedMethodInliningPolicy.Loops,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request()) is not null);
    }

    // ILLink removes the code a feature switch's branch cuts off before .NET's JIT measures a callee, so the
    // always-inline size counts only what specialization leaves: 20 IL bytes with 6 folded away are 14.
    [Theory]
    [InlineData(new int[0], false)]
    [InlineData(new[] { 2, 3, 4, 5, 6, 7 }, true)]
    [InlineData(new[] { 2, 3, 4 }, false)]
    public void TheAlwaysInlineSizeCountsOnlyTheCodeSpecializationLeaves(int[] removed, bool resolves)
    {
        var callee = LoopsPolicyCallee(LeafBody(LeafShape.Straight, 20), Removing(removed));

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request()) is not null);
    }

    // An instruction the decoder expanded (a call a platform guard proves false: its argument pops and a constant)
    // keeps its IL bytes: it counts once, and goes only when every instruction made from it is a nop. Here 13
    // one-byte instructions, a five-byte call expanded to three and the return, 19 bytes in all.
    [Theory]
    [InlineData(new int[0], false)]
    [InlineData(new[] { 13, 14 }, false)]
    [InlineData(new[] { 13, 14, 15 }, true)]
    public void AnExpandedInstructionCountsOnceAndGoesWithAllItsParts(int[] removed, bool resolves)
    {
        CilInstruction[] expanded =
        [
            new(13, 14, CilOperation.Pop, new CilOperand.None()),
            new(14, 15, CilOperation.Pop, new CilOperand.None()) { OriginalOffset = 13 },
            new(15, 18, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)) { OriginalOffset = 13 },
        ];
        ImmutableArray<CilInstruction> body =
        [
            .. LeafBody(LeafShape.Straight, 14).Take(13),
            .. expanded,
            new(18, 19, CilOperation.Return, new CilOperand.None()),
        ];
        var callee = LoopsPolicyCallee(body, Removing(removed));

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request()) is not null);
    }

    // A body whose switch was lowered is renumbered one unit per instruction, each keeping its IL offset as its
    // source: there an instruction spans up to the next source offset. Nine instructions two IL bytes apart are 17
    // bytes, the last a byte; one of them removed leaves 15.
    [Theory]
    [InlineData(new int[0], false)]
    [InlineData(new[] { 3 }, true)]
    public void ARenumberedBodyMeasuresEachInstructionToTheNextSourceOffset(int[] removed, bool resolves)
    {
        var callee = LoopsPolicyCallee(Spaced(LeafBody(LeafShape.Straight, 9), 2), Removing(removed));

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request()) is not null);
    }

    // A nop in the IL is not code a fold removed, and counts: 16 instructions and a nop are 17 bytes.
    [Fact]
    public void ANopInTheILStillCounts()
    {
        ImmutableArray<CilInstruction> body =
        [
            new(0, 1, CilOperation.Nop, new CilOperand.None()),
            .. LeafBody(LeafShape.Straight, 16).Select(static instruction =>
                instruction with { Offset = instruction.Offset + 1, NextOffset = instruction.NextOffset + 1 }),
        ];

        var callee = LoopsPolicyCallee(body, null);

        Assert.Null(callee.Resolver().Resolve(callee.Request()));
    }

    // The leaf tier's IL budget counts the same bytes: 33 three-byte instructions, a 40-byte one a fold removed and
    // the return are 100 bytes, within the 128 a leaf of more than 32 instructions may take inside a loop.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void TheLeafTiersILBudgetCountsOnlyTheCodeSpecializationLeaves(bool folded, bool resolves)
    {
        ImmutableArray<CilInstruction> body =
        [
            .. Enumerable.Range(0, 33).Select(static index =>
                new CilInstruction(index * 3, index * 3 + 3, CilOperation.LoadInt32, new CilOperand.ConstantI4(index))),
            new(99, 139, CilOperation.LoadInt32, new CilOperand.ConstantI4(33)),
            new(139, 140, CilOperation.Return, new CilOperand.None()),
        ];
        var callee = new Fixture(byReferenceParameter: false, instructions: body)
        {
            Specialize = folded ? Removing([33]) : null,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LeafBodyILBytes = ManagedInliningResolver.LeafBodyILBytes,
        };

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request() with { InLoop = true }) is not null);
    }

    private static Fixture LoopsPolicyCallee(
        ImmutableArray<CilInstruction> body, Func<CilMethodBody, CilMethodBody>? specialize) =>
        new(byReferenceParameter: false, instructions: body)
        {
            Specialize = specialize,
            Policy = ManagedMethodInliningPolicy.Loops,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

    // A specialization that leaves the instructions at these positions as nops, as a folded branch leaves its code.
    private static Func<CilMethodBody, CilMethodBody> Removing(int[] positions) => body => body with
    {
        Instructions = [.. body.Instructions.Select((instruction, index) => positions.Contains(index)
            ? instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
            : instruction)],
    };

    [Theory]
    // .NET's JIT expands the core library's intrinsics in place, so a small intrinsic asks to be inlined as
    // AggressiveInlining does, outside loops too, under each policy that honors the ask; a body past the small tier
    // is a software fallback and asks for nothing.
    [InlineData(ManagedMethodInliningPolicy.Loops, 8, true)]
    [InlineData(ManagedMethodInliningPolicy.Loops, 24, false)]
    [InlineData(ManagedMethodInliningPolicy.Speed, 24, false)]
    public void ASmallIntrinsicAsksToBeInlined(ManagedMethodInliningPolicy policy, int instructions, bool resolves)
    {
        Fixture Callee(bool intrinsic) => new(byReferenceParameter: false, intrinsicAttribute: intrinsic,
            instructions: LeafBody(LeafShape.ForwardBranch, instructions))
        {
            Policy = policy,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

        var callee = Callee(intrinsic: true);
        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request()) is not null);
        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request() with { Nested = true }) is not null);
        // Without the attribute the same body asks for nothing, though the loops policy inlines one within the JIT's
        // always-inline size anyway.
        var plain = Callee(intrinsic: false);
        Assert.Equal(policy == ManagedMethodInliningPolicy.Loops && instructions <= ManagedInliningResolver.AlwaysInlineILBytes,
            plain.Resolver().Resolve(plain.Request() with { Nested = true }) is not null);
    }

    [Theory]
    // Inside a loop the loops policy takes what the speed policy takes there: a small
    // body, a leaf or a loop body, but not the priority shapes. Outside a loop
    // it takes a callee marked AggressiveInlining, a field accessor, which
    // inlining only shrinks, and a callee within the JIT's always-inline size, as
    // the small one here is.
    [InlineData(CalleeShape.Small, false, true, true)]
    [InlineData(CalleeShape.Small, false, false, true)]
    [InlineData(CalleeShape.Leaf, false, true, true)]
    [InlineData(CalleeShape.Leaf, false, false, false)]
    [InlineData(CalleeShape.LoopBody, false, true, true)]
    [InlineData(CalleeShape.LoopBody, false, false, false)]
    [InlineData(CalleeShape.ByReferencePriority, false, true, false)]
    [InlineData(CalleeShape.ByReferencePriority, false, false, false)]
    [InlineData(CalleeShape.Small, true, true, true)]
    [InlineData(CalleeShape.Small, true, false, true)]
    [InlineData(CalleeShape.ByReferencePriority, true, false, true)]
    [InlineData(CalleeShape.FieldAccessor, false, true, true)]
    [InlineData(CalleeShape.FieldAccessor, false, false, true)]
    public void TheLoopsPolicyInlinesInsideLoopsAndWhatTheCalleeAsksFor(CalleeShape shape, bool aggressive, bool inLoop, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: shape == CalleeShape.ByReferencePriority, aggressive: aggressive,
            callOperation: shape == CalleeShape.FieldAccessor ? CilOperation.CallVirtual : CilOperation.Call,
            instanceFieldAccessor: shape == CalleeShape.FieldAccessor,
            instructions: shape switch
            {
                CalleeShape.FieldAccessor => null,
                CalleeShape.Leaf => LeafBody(LeafShape.Straight, 24),
                CalleeShape.LoopBody => LeafBody(LeafShape.ForwardBranch, 40),
                // Larger than the small and leaf tiers and branching too often for a loop body: only its byref
                // parameter makes it a candidate.
                CalleeShape.ByReferencePriority => LeafBody(LeafShape.ManyBranches, 50),
                _ => LeafBody(LeafShape.Straight, 8),
            })
        {
            Policy = ManagedMethodInliningPolicy.Loops,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

        var request = callee.Request() with { InLoop = inLoop };
        Assert.Equal(resolves, callee.Resolver().Resolve(request) is not null);
        Assert.Equal(resolves, callee.Resolver().Resolve(request with { Nested = true }) is not null);
    }

    [Theory]
    // Outside a loop the loops policy also takes a small callee that receives an address: an argument by reference
    // or a value type's instance. A larger one stays a call there, as does a small one that receives no address, and
    // a nested round leaves one that allocates. Each instruction here spans three IL bytes, as field and argument
    // loads do, so no callee is within the always-inline size.
    [InlineData(true, false, 8, false, true)]
    [InlineData(false, true, 8, false, true)]
    [InlineData(false, false, 8, false, false)]
    [InlineData(true, false, 24, false, false)]
    [InlineData(true, false, 8, true, false)]
    public void TheLoopsPolicyInlinesASmallCalleeThatReceivesAnAddressAnywhere(
        bool byReference, bool valueTypeInstance, int instructions, bool allocates, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: byReference, instance: valueTypeInstance,
            valueType: valueTypeInstance,
            instructions: [.. LeafBody(allocates ? LeafShape.ArrayAllocation : LeafShape.Straight, instructions)
                .Select(static instruction => instruction with { OriginalOffset = instruction.Offset * 3 })])
        {
            Policy = ManagedMethodInliningPolicy.Loops,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request() with { Nested = allocates }) is not null);
    }

    // Under the loops policy, so does passing it to a value type's constructor that reads it before anything its caller
    // could see, as a GetEnumerator does.
    [Theory]
    [InlineData("reads the receiver", true)]
    [InlineData("reads the receiver, its second argument", true)]
    [InlineData("does not read the receiver", false)]
    [InlineData("is not given the receiver", false)]
    [InlineData("constructs an object", false)]
    [InlineData("initializes its type first", false)]
    [InlineData("is the compiler's own", false)]
    [InlineData("has no body", false)]
    [InlineData("reads the receiver", false, ManagedMethodInliningPolicy.Speed)]
    public void ACallvirtTargetMayPassItsReceiverToAConstructorThatReadsIt(
        string constructor, bool resolves, ManagedMethodInliningPolicy policy = ManagedMethodInliningPolicy.Loops)
    {
        var second = constructor == "reads the receiver, its second argument";
        var type = CliTypeIdentity.Named(new("InliningTests"), "", "Cursor", isValueType: constructor != "constructs an object");
        var signature = MethodSignatureModel.Create(CliValueKind.Void,
            [.. Enumerable.Repeat(CliValueKind.ManagedReference, second ? 2 : 1)]);
        var construction = new CilOperand.MethodInstance(new(
            new(Fixture.ConstructorKey, new(new("InliningTests"), 0x02000009), ".ctor", false, signature,
                constructor == "has no body" ? 0 : 1),
            type, [], signature));
        CilInstruction receiver = new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(0));
        CilInstruction constant = new(0, 1, CilOperation.LoadNull, new CilOperand.None());
        var callee = new Fixture(byReferenceParameter: false, callOperation: CilOperation.CallVirtual, instance: true,
            instructions:
            [
                .. second ? new[] { constant } : [],
                constructor == "is not given the receiver" ? constant with { Offset = 1, NextOffset = 2 } : receiver,
                new(2, 3, CilOperation.NewObject, construction),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ])
        {
            Policy = policy,
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            InitializesConstructedType = constructor == "initializes its type first",
            HandlesConstructor = constructor == "is the compiler's own",
            ConstructorBody =
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(second ? 2 : 1)),
                constructor == "does not read the receiver"
                    ? new(2, 3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0))
                    : new(2, 3, CilOperation.LoadField, new CilOperand.Entity(new(new("InliningTests"), 0x04000001))),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ],
        };

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request() with { InLoop = true }) is not null);
    }

    public enum CalleeShape { Small, Leaf, LoopBody, ByReferencePriority, FieldAccessor }

    // An inlined callvirt target must fault on a null receiver before any other
    // effect, as the callvirt would. Reading a property of the receiver first
    // does: a callvirt checks it, and the accessor a call reaches loads from it.
    [Theory]
    [InlineData(CilOperation.Call, true, true)]
    [InlineData(CilOperation.CallVirtual, true, true)]
    [InlineData(CilOperation.Call, false, false)]
    [InlineData(CilOperation.CallVirtual, false, false)]
    public void ACallvirtTargetMayReadAReceiverPropertyFirst(CilOperation read, bool onReceiver, bool resolves)
    {
        var callee = new Fixture(byReferenceParameter: false, callOperation: CilOperation.CallVirtual, instance: true,
            instructions:
            [
                onReceiver
                    ? new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0))
                    : new(0, 1, CilOperation.LoadNull, new CilOperand.None()),
                new(1, 2, read, new CilOperand.Entity(Fixture.AccessorKey)),
                new(2, 3, CilOperation.Return, new CilOperand.None()),
            ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
        };

        Assert.Equal(resolves, callee.Resolver().Resolve(callee.Request()) is not null);
    }

    // A class's instance method that takes an argument by reference is inlined where the call passes a local's address, within the
    // JIT's budget, as a static one is. It passes its instance on before it reads anything of it, so a callvirt's check moves
    // to that call.
    [Theory]
    [InlineData("inlined", true)]
    [InlineData("called without a check", true)]
    [InlineData("in a loop", true)]
    [InlineData("no local's address", false)]
    [InlineData("nested", false)]
    [InlineData("under the loops policy", false)]
    [InlineData("past the budget", false)]
    [InlineData("allocates", false)]
    [InlineData("of a value type", false)]
    [InlineData("by value", false)]
    public void AnInstanceMethodThatAnswersThroughALocalsAddressIsInlined(string call, bool resolves)
    {
        var fixture = AnswersThroughAddress(call, call == "called without a check" ? CilOperation.Call : CilOperation.CallVirtual,
            new CilOperand.Entity(Fixture.AccessorKey), "recursive");

        Assert.Equal(resolves, fixture.Resolver().Resolve(Passing(fixture, call)) is not null);
    }

    [Theory]
    [InlineData(CilOperation.Call, CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual, CilOperation.CallVirtual)]
    public void TheCallvirtsCheckMovesToTheCalleesOwnCall(CilOperation call, CilOperation inlined)
    {
        // The recursive accessor reads nothing of its instance as far as it is followed.
        var fixture = AnswersThroughAddress("inlined", call, new CilOperand.Entity(Fixture.AccessorKey), "recursive");

        var plan = fixture.Resolver().Resolve(Passing(fixture, "inlined"));

        Assert.Equal(inlined, plan!.Body.Instructions[1].Operation);
        Assert.Equal(CilOperation.Call, fixture.Body.Instructions[1].Operation);
        Assert.NotEmpty(plan.InstructionEntryStacks);
        Assert.True(plan.ILBytes > 0);
    }

    // A callee that starts with something else has no call to make the check in.
    [Fact]
    public void ACalleeThatCannotKeepTheCallvirtsCheckStaysACall()
    {
        var fixture = AnswersThroughAddress("starts with a constant", CilOperation.CallVirtual, new CilOperand.Entity(Fixture.AccessorKey), "recursive");

        Assert.Null(fixture.Resolver().Resolve(Passing(fixture, "inlined")));
    }

    private static ManagedInliningRequest Passing(Fixture fixture, string call) => fixture.Request() with
    {
        LocalAddressArguments = call == "no local's address" ? [] : [1],
        InLoop = call == "in a loop",
        Nested = call == "nested",
    };

    private static Fixture AnswersThroughAddress(string kind, CilOperation call, CilOperand accessor, string shape)
    {
        // The accessor's result is stored through the argument, after as many constants as the body is to be long.
        var padding = kind == "past the budget" ? ManagedInliningResolver.ByReferenceBodyILBytes : 1;
        List<(CilOperation Operation, CilOperand Operand)> code =
        [
            kind == "starts with a constant" ? (CilOperation.LoadNull, new CilOperand.None()) : (CilOperation.LoadArgument, new CilOperand.Index(0)),
            (CilOperation.Call, accessor),
            (CilOperation.Pop, new CilOperand.None()),
        ];
        for (var index = 0; index < padding; index++)
        {
            code.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(index)));
            if (kind == "allocates") code.Add((CilOperation.NewArray, new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4))));
            code.Add((CilOperation.Pop, new CilOperand.None()));
        }
        code.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(1)));
        code.Add((CilOperation.Return, new CilOperand.None()));
        return new(byReferenceParameter: false, callOperation: call, instance: true, instanceByReference: kind != "by value",
            valueType: kind == "of a value type",
            instructions: [.. code.Select(static (item, offset) => new CilInstruction(offset, offset + 1, item.Operation, item.Operand))])
        {
            AccessorShape = shape,
            Policy = kind == "under the loops policy" ? ManagedMethodInliningPolicy.Loops : ManagedMethodInliningPolicy.Speed,
        };
    }

    // A call the accessor makes on the receiver is followed two calls deep, and
    // one to a method without a body proves nothing. Nor does a read inside the accessor's own try.
    [Theory]
    [InlineData("recursive")]
    [InlineData("bodiless")]
    [InlineData("guarded")]
    public void AReceiverPropertyMustReachItsFieldSoonAndThroughABody(string accessor)
    {
        var callee = new Fixture(byReferenceParameter: false, callOperation: CilOperation.CallVirtual, instance: true,
            instructions:
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.Call, new CilOperand.Entity(Fixture.AccessorKey)),
                new(2, 3, CilOperation.Return, new CilOperand.None()),
            ])
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            AccessorShape = accessor,
        };

        Assert.Null(callee.Resolver().Resolve(callee.Request()));
    }

    // The speed policy takes each of these inside a loop: a callee marked AggressiveInlining, a small one with a byref
    // parameter, a loop body past the small tier, and a small one that asks for nothing.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, false, false)]
    public void TheSpeedPolicyTakesAskedForSmallAndLoopBodyCalleesInALoop(bool aggressive, bool byReference, bool loopBody)
    {
        var callee = new Fixture(byReferenceParameter: byReference, aggressive: aggressive,
            instructions: loopBody ? LeafBody(LeafShape.ForwardBranch, 40) : LeafBody(LeafShape.Straight, 8))
        {
            SmallBodyLimit = ManagedInliningResolver.SmallBodyInstructionLimit,
            LeafBodyLimit = ManagedInliningResolver.LeafBodyInstructionLimit,
            LoopBodyLimit = ManagedInliningResolver.LoopBodyInstructionLimit,
        };

        Assert.NotNull(callee.Resolver().Resolve(callee.Request() with { InLoop = true }));
    }

    public enum LeafShape
    {
        Straight,
        ForwardBranch,
        BackwardBranch,
        Call,
        ArrayAllocation,
        ObjectAllocation,
        ValueConstruction,
        ThrownException,
        ManyBranches,
    }

    // Counts every instruction, including the final return.
    private static ImmutableArray<CilInstruction> LeafBody(LeafShape shape, int count)
    {
        var assembly = new AssemblyIdentity("InliningTests");
        var constructor = new CilOperand.MethodInstance(new(
            new(new(assembly, 0x06000009), new(assembly, 0x02000002), ".ctor", false,
                MethodSignatureModel.Create(CliValueKind.Void), 1),
            CliTypeIdentity.Named(assembly, "", "Reference", false), [],
            MethodSignatureModel.Create(CliValueKind.Void)));
        CilInstruction[] head = shape switch
        {
            LeafShape.ForwardBranch => [new(0, 1, CilOperation.Branch, new CilOperand.BranchTarget(count - 1))],
            LeafShape.BackwardBranch => [new(0, 1, CilOperation.Branch, new CilOperand.BranchTarget(0))],
            LeafShape.ManyBranches => [.. Enumerable.Range(0, ManagedInliningResolver.LoopBodyBranchLimit + 1).Select(index =>
                new CilInstruction(index, index + 1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(count - 1)))],
            LeafShape.Call => [new(0, 1, CilOperation.Call, new CilOperand.None())],
            LeafShape.ArrayAllocation => [new(0, 1, CilOperation.NewArray,
                new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4)))],
            LeafShape.ObjectAllocation => [new(0, 1, CilOperation.NewObject, constructor)],
            LeafShape.ValueConstruction => [new(0, 1, CilOperation.NewObject, new CilOperand.MethodInstance(
                ((CilOperand.MethodInstance)constructor).Value with
                {
                    DeclaringType = CliTypeIdentity.Named(assembly, "", "Value", true),
                }))],
            LeafShape.ThrownException =>
            [
                new(0, 1, CilOperation.NewObject, constructor),
                new(1, 2, CilOperation.Throw, new CilOperand.None()),
            ],
            _ => [],
        };
        return
        [
            .. head,
            .. Enumerable.Range(head.Length, count - 1 - head.Length).Select(static index =>
                new CilInstruction(index, index + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(index))),
            new(count - 1, count, CilOperation.Return, new CilOperand.None()),
        ];
    }

    public enum RejectedCandidate
    {
        Unresolved,
        NonCall,
        Instance,
        NoBody,
        NoInlining,
        // A method that needs the JavaScript host the program lacks (NW1023 names it at every level).
        NeedsJavaScriptHost,
        OpenLocal,
        Recursive,
        // The call was copied out of the target's own body by an earlier inline (CilInstruction.InlinedFrom).
        InlinedThrough,
        NotPriority,
        WrongBody,
        ExceptionRegion,
        Empty,
        ReturnNotLast,
        MultipleReturns,
        LocalTypeMismatch,
        StaticCallVirtual,
        ValueTypeInstance,
        OverridableCallVirtual,
        // A public attribute query (CustomAttributeExtensions.GetCustomAttribute), whose call the lowering reads.
        AttributeQuery,
        // A scan of the type table (Type.FindByName), which reachability reads by the method reached.
        TypeTableScan,
    }

    public enum AggregateWrapper
    {
        Valid,
        WithConstant,
        NoAddress,
        ScalarAddress,
        HasLocal,
        UnsupportedOperation,
        DifferentReturn,
        NoCall,
        BadAddressIndex,
        BadReturnIndex,
    }

    // Origins that know no producer: the walk back alone finds an address.
    private static readonly IJoinedLocalAddressesFactory NoAddresses = new JoinedLocalAddressesFactory(new GivenOrigins(null));
    private static readonly IInlinedCopyCounter Copies = new InlineChainCopyCounter(
        new NetWasm.Compiler.Analysis.Inlining.GrowingRecursion.GrownCopyDetector(
            new NetWasm.Compiler.Analysis.GenericCycles.InstantiationGrowthDetector(),
            new NetWasm.Compiler.Analysis.Inlining.GrowingRecursion.BuiltDefinitionReader(new Fixture())));
    private static readonly ISelfTailCallFinder NoTailCalls = new TailCallsAt([]);
    private static readonly ICompilerHandledCallClassifier Handled = new CompilerHandledCallClassifier(new Fixture());
    private static readonly IInPlaceReceiverDecider InPlace = new InPlaceReceiverDecider();
    private static readonly ILocalAddressArgumentFinder Addresses = new LocalAddressArgumentFinder();
    private static readonly IConstructorDereferenceDecider Dereferences = new ConstructorDereferenceDecider();
    private static readonly IReceiverCheckKeeper Checks = new ReceiverCheckKeeper(new UnusedCalledMethodResolver(), new Fixture());

    private sealed class TailCallsAt(ImmutableArray<int> sites) : ISelfTailCallFinder
    {
        public ImmutableArray<int> Find(CilMethodBody body) => sites;
    }

    // The origins a fixture states, or none known.
    private sealed class GivenOrigins(StackValueOrigins? origins) : IMethodBodyValueOriginAnalysis
    {
        public StackValueOrigins Analyze(CilMethodBody body) => origins ?? new(
            [.. body.Instructions.Select(static _ => ImmutableArray<int>.Empty)],
            ImmutableDictionary<int, ImmutableHashSet<int>>.Empty,
            new HashSet<int>());
    }

    private sealed class Fixture :
        IMethodBodyReader, ICalleeMethodBodyReader,
        IMethodSpecializer,
        ICalledMethodResolver,
        IManagedInliningBodyValidator,
        IMethodInitializationTriggerClassifier,
        IRuntimeIntrinsicRegistry
    {
        public bool TryReadMethodBody(
            MethodDefinitionModel method,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
            new CalleeMethodBodyReader(this).TryReadMethodBody(method, out body);

        public bool TryReadMethodBody(
            MethodInstanceModel method,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
            new CalleeMethodBodyReader(this).TryReadMethodBody(method, out body);

        private static readonly AssemblyIdentity Assembly = new("InliningTests");
        private static readonly CliTypeIdentity Int32 =
            CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        private static readonly CliTypeIdentity Owner =
            CliTypeIdentity.Named(Assembly, "", "Owner", false);
        private static readonly CliTypeIdentity Aggregate =
            CliTypeIdentity.Named(Assembly, "", "Aggregate", true);
        private static readonly CliTypeIdentity OtherAggregate =
            CliTypeIdentity.Named(Assembly, "", "OtherAggregate", true);
        private readonly RejectedCandidate? _rejection;
        private readonly CilOperation? _operation;
        private readonly CilOperation _callOperation;
        private readonly bool _invalidTarget;
        private readonly ImmutableArray<CilInstruction>? _instructions;

        public Fixture(
            bool byReferenceParameter = true,
            bool aggressive = false,
            RejectedCandidate? rejection = null,
            CilOperation? operation = null,
            CilOperation callOperation = CilOperation.Call,
            bool instanceFieldAccessor = false,
            bool isVirtual = false,
            bool isFinal = false,
            CilOperation fieldOperation = CilOperation.LoadField,
            bool includeAccessorNops = false,
            AggregateWrapper? aggregateWrapper = null,
            bool invalidTarget = false,
            bool instance = false,
            ImmutableArray<CilInstruction>? instructions = null,
            int import = 0,
            bool constructed = false,
            bool valueType = false,
            bool intrinsicAttribute = false,
            bool instanceByReference = false)
        {
            valueType |= rejection == RejectedCandidate.ValueTypeInstance;
            constructed |= rejection == RejectedCandidate.OpenLocal;
            _rejection = rejection;
            _instructions = instructions;
            _operation = operation;
            _callOperation = rejection is
                RejectedCandidate.StaticCallVirtual or
                RejectedCandidate.ValueTypeInstance or
                RejectedCandidate.OverridableCallVirtual
                ? CilOperation.CallVirtual
                : callOperation;
            _invalidTarget = invalidTarget;
            var isInstance = instance || instanceFieldAccessor || rejection is
                RejectedCandidate.Instance or
                RejectedCandidate.ValueTypeInstance or
                RejectedCandidate.OverridableCallVirtual;
            var parameter = aggregateWrapper is null
                ? byReferenceParameter && rejection != RejectedCandidate.NotPriority
                    ? CliTypeIdentity.ManagedByReference(Int32)
                    : Int32
                : Aggregate;
            var returnType = aggregateWrapper == AggregateWrapper.DifferentReturn
                ? OtherAggregate
                : aggregateWrapper is null
                    ? Int32
                    : Aggregate;
            ImmutableArray<CliTypeIdentity> parameters =
                aggregateWrapper == AggregateWrapper.ScalarAddress
                ? [Aggregate, Int32]
                : aggregateWrapper is null
                    ? [parameter]
                    : [Aggregate, Aggregate];
            CliTypeIdentity[] signatureParameters = isInstance
                ? instanceByReference ? [CliTypeIdentity.ManagedByReference(Int32)] : []
                : [.. parameters];
            var definition = new MethodDefinitionModel(
                new(Assembly, 0x06000002),
                new(Assembly, 0x02000001),
                rejection switch
                {
                    RejectedCandidate.AttributeQuery => "GetCustomAttribute",
                    RejectedCandidate.TypeTableScan => "FindByName",
                    _ => "Leaf",
                },
                !isInstance,
                MethodSignatureModel.Create(
                    returnType,
                    signatureParameters),
                rejection == RejectedCandidate.NoBody ? 0 : 1)
            {
                IsAggressiveInlining = aggressive,
                IsIntrinsic = intrinsicAttribute,
                IsNoInlining = rejection == RejectedCandidate.NoInlining,
                RequiresJavaScriptHost = rejection == RejectedCandidate.NeedsJavaScriptHost,
                GenericArity = constructed ? 1 : 0,
                IsVirtual = isVirtual || rejection == RejectedCandidate.OverridableCallVirtual,
                IsFinal = isFinal,
                JSImport = import == 1 ? new("leaf", "fixture") : null,
                WitImport = import == 2 ? new("fixture", "leaf") : null,
                NativeImport = import == 3 ? new("fixture", "leaf", 0, false, false, null) : null,
            };
            Target = new(
                definition,
                valueType ? Int32 : rejection switch
                {
                    RejectedCandidate.AttributeQuery =>
                        CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System.Reflection", "CustomAttributeExtensions", false),
                    RejectedCandidate.TypeTableScan => CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "Type", false),
                    _ => Owner,
                },
                constructed ? [Int32] : [],
                definition.Signature);
            Caller = rejection == RejectedCandidate.Recursive
                ? Target
                : CreateCaller();
            Body = CreateBody(instanceFieldAccessor || rejection is
                    RejectedCandidate.ValueTypeInstance or
                    RejectedCandidate.OverridableCallVirtual,
                fieldOperation,
                includeAccessorNops,
                aggregateWrapper);
        }

        public MethodInstanceModel Caller { get; }
        public MethodInstanceModel Target { get; }
        public CilMethodBody Body { get; private init; }
        public int SpecializerCalls { get; private set; }
        public bool RequiresInitialization { get; init; }
        // The size tier is off by default so each proof tier is tested on its own.
        public int SmallBodyLimit { get; init; }
        public int LeafBodyLimit { get; init; }

        public int LoopBodyLimit { get; init; }

        public int LeafBodyILBytes { get; init; }

        public ManagedMethodInliningPolicy Policy { get; init; } = ManagedMethodInliningPolicy.Speed;
        public bool Classify(MethodDefinitionModel method) =>
            RequiresInitialization || InitializesConstructedType && method.Key == ConstructorKey;
        public bool IsIntrinsic { get; init; }

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return IsIntrinsic || HandlesConstructor && method == ConstructorKey;
        }
        public int BodyValidationCalls { get; private set; }

        public ManagedInliningResolver Resolver(ProgramInliningChoices? programInlining = null) => new(
            this,
            this,
            this,
            this,
            Policy, this, this, JoinedAddresses, Copies, new TailCallsAt(TailCalls), new CompilerHandledCallClassifier(this), InPlace, Addresses, Dereferences, new ReceiverCheckKeeper(this, this),
            SmallBodyLimit, LeafBodyLimit, LoopBodyLimit, LeafBodyILBytes, programInlining, ProtectedCallees);

        // Where the callee calls itself in tail position.
        public ImmutableArray<int> TailCalls { get; init; } = [];

        // Another caller, in place of the fixture's own.
        public Func<MethodInstanceModel, MethodInstanceModel>? CallerOf { get; init; }

        public ManagedInliningRequest Request() => new(
            CallerOf?.Invoke(Target) ?? Caller,
            new(
                0,
                1,
                _rejection == RejectedCandidate.NonCall
                    ? CilOperation.LoadInt32
                    : _callOperation,
                new CilOperand.MethodInstance(Target))
            {
                InlinedFrom = _rejection == RejectedCandidate.InlinedThrough
                    ? new InlineChain("Other", new InlineChain(Target.CanonicalName, null))
                    : CallChain,
            });

        // The methods the request's call was inlined through.
        public InlineChain? CallChain { get; init; }

        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => Body;

        public bool Unreadable { get; init; }

        public CilMethodBody ReadMethodBody(MethodInstanceModel method) =>
            Unreadable
            ? throw new CompilerException(new(DiagnosticCode.MissingApi, "missing member"))
            : method.Definition.Key == AccessorKey
            ? Body with
            {
                Method = method.Definition,
                Instructions =
                [
                    new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                    AccessorShape == "recursive"
                        ? new(1, 2, CilOperation.Call, new CilOperand.Entity(AccessorKey))
                        : new(1, 2, CilOperation.LoadField, new CilOperand.Entity(new(Assembly, 0x04000001))),
                    new(2, 3, CilOperation.Return, new CilOperand.None()),
                ],
                ExceptionRegions = AccessorShape == "guarded" ? [new(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)] : [],
            }
            : method.Definition.Key == OtherKey
            ? Body with { Method = method.Definition }
            : method.Definition.Key == ConstructorKey
            ? Body with { Method = method.Definition, Instructions = ConstructorBody }
            : method.Definition.Key == CalleeKey && CalleeShape is { } shape
                ? Body with
                {
                    Method = method.Definition,
                    Instructions =
                    [
                        .. Enumerable.Range(0, shape.Instructions - 1).Select(index =>
                            CalleeAllocates && index == shape.Instructions - 2
                                ? new CilInstruction(index, index + 1, CilOperation.NewArray, new CilOperand.TypeIdentity(Int32))
                                : new CilInstruction(index, index + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(index))),
                        new(shape.Instructions - 1, shape.Instructions, CilOperation.Return, new CilOperand.None()),
                    ],
                }
                : Body;

        // The method that a call without an operand in the leaf's body reaches.
        public (bool Aggressive, int Instructions, int RelativeVirtualAddress)? CalleeShape { get; init; }

        // The callee is a core library intrinsic, and its body allocates an array before it returns.
        public bool CalleeIntrinsic { get; init; }
        public bool CalleeAllocates { get; init; }

        private static readonly EntityKey CalleeKey = new(Assembly, 0x06000009);

        // A constructor that a newobj in the leaf's body names, and what it does.
        public static readonly EntityKey ConstructorKey = new(Assembly, 0x0600000d);

        // A second method with the callee's body.
        public static readonly EntityKey OtherKey = new(Assembly, 0x06000077);

        public ImmutableArray<CilInstruction> ConstructorBody { get; init; }

        public bool InitializesConstructedType { get; init; }

        public bool HandlesConstructor { get; init; }

        // An instance field accessor that a call with its key as the operand reaches.
        public static readonly EntityKey AccessorKey = new(Assembly, 0x0600000a);

        // The accessor reads a field, calls itself, has no body, or reads the field inside a try.
        public string AccessorShape { get; init; } = "field";

        private MethodInstanceModel Accessor => Target with
        {
            Definition = new MethodDefinitionModel(AccessorKey, Target.Definition.DeclaringType, "get_Value", false,
                MethodSignatureModel.Create(Int32), AccessorShape == "bodiless" ? 0 : 1),
            Signature = MethodSignatureModel.Create(Int32),
        };

        // The callee takes its argument by reference while the leaf takes it by value, as a public method that
        // passes its parameter's address to a private overload does.
        public bool CalleeByReference { get; init; }

        private MethodSignatureModel CalleeSignature => CalleeByReference
            ? MethodSignatureModel.Create(Int32, [CliTypeIdentity.ManagedByReference(Int32)])
            : Target.Definition.Signature;

        private MethodInstanceModel Callee(bool aggressive, int relativeVirtualAddress) => Target with
        {
            Definition = new MethodDefinitionModel(CalleeKey, Target.Definition.DeclaringType, "Callee", true,
                CalleeSignature, relativeVirtualAddress)
            {
                IsAggressiveInlining = aggressive,
                IsIntrinsic = CalleeIntrinsic,
            },
            Signature = CalleeSignature,
        };

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            SpecializerCalls++;
            return Specialize?.Invoke(body) ?? body;
        }

        // What specialization does to the body as read; nothing by default.
        public Func<CilMethodBody, CilMethodBody>? Specialize { get; init; }

        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            _rejection == RejectedCandidate.Unresolved ? null
            : instruction.Operand is CilOperand.Entity { Key: var key } && key == AccessorKey ? Accessor
            : instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance constructor } ? constructor.Value
            // A call to one of string's own methods reaches it.
            : instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value.DeclaringType.CanonicalName: "primitive:string" } call }
                ? call.Value
            : instruction.Operand is CilOperand.None && CalleeShape is { } shape ? Callee(shape.Aggressive, shape.RelativeVirtualAddress)
            : Target;

        public ImmutableArray<CilExceptionRegion> Regions { init => Body = Body with { ExceptionRegions = value }; }

        public IProtectedCalleeClassifier? ProtectedCallees { get; init; }

        // The entry stacks the validator reports, in place of a value only at each return.
        public ImmutableDictionary<int, ImmutableArray<CliValueKind>>? EntryStacks { get; init; }

        public IJoinedLocalAddressesFactory JoinedAddresses { get; init; } = NoAddresses;
        public StackDictionary Validate(
            CilMethodBody body)
        {
            BodyValidationCalls++;
            return EntryStacks ?? body.Instructions
                .Where(static instruction =>
                    instruction.Operation == CilOperation.Return)
                .ToImmutableDictionary(
                    static instruction => instruction.Offset,
                    _ => Target.Signature.ReturnType == CliValueKind.Void
                        ? ImmutableArray<CliValueKind>.Empty
                        : [Target.Signature.ReturnType]);
        }

        private CilMethodBody CreateBody(
            bool instanceFieldAccessor,
            CilOperation fieldOperation,
            bool includeAccessorNops,
            AggregateWrapper? aggregateWrapper)
        {
            var method = _rejection == RejectedCandidate.WrongBody
                ? new MethodDefinitionModel(
                    new(Assembly, 0x06000003),
                    Target.Definition.DeclaringType,
                    "Other",
                    true,
                    Target.Signature,
                    1)
                : Target.Definition;
            ImmutableArray<CilInstruction> instructions = _rejection switch
            {
                RejectedCandidate.Empty => [],
                RejectedCandidate.ReturnNotLast =>
                [
                    new(0, 1, CilOperation.Return, new CilOperand.None()),
                    new(1, 2, CilOperation.Nop, new CilOperand.None()),
                ],
                RejectedCandidate.MultipleReturns =>
                [
                    new(0, 1, CilOperation.Return, new CilOperand.None()),
                    new(1, 2, CilOperation.Return, new CilOperand.None()),
                ],
                _ when _instructions is { } custom => custom,
                _ when _operation is { } operation =>
                [
                    new(0, 1, operation, Operand(operation, _invalidTarget)),
                    new(1, 2, CilOperation.Return, new CilOperand.None()),
                ],
                _ when instanceFieldAccessor && includeAccessorNops =>
                [
                    new(0, 1, CilOperation.Nop, new CilOperand.None()),
                    new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(0)),
                    new(2, 3, CilOperation.Nop, new CilOperand.None()),
                    new(
                        3,
                        4,
                        fieldOperation,
                        new CilOperand.Entity(new(Assembly, 0x04000001))),
                    new(4, 5, CilOperation.Nop, new CilOperand.None()),
                    new(5, 6, CilOperation.Return, new CilOperand.None()),
                ],
                _ when instanceFieldAccessor =>
                [
                    new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                    new(
                        1,
                        2,
                        fieldOperation,
                        new CilOperand.Entity(new(Assembly, 0x04000001))),
                    new(2, 3, CilOperation.Return, new CilOperand.None()),
                ],
                _ when aggregateWrapper is { } wrapper => AggregateInstructions(wrapper),
                _ =>
                [
                    new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                    new(1, 2, CilOperation.Return, new CilOperand.None()),
                ],
            };
            var body = new CilMethodBody(
                method,
                1,
                _rejection is RejectedCandidate.LocalTypeMismatch or RejectedCandidate.OpenLocal ||
                    aggregateWrapper == AggregateWrapper.HasLocal
                    ? [CliValueKind.I4]
                    : [],
                instructions)
            {
                LocalSignatureTypes = aggregateWrapper == AggregateWrapper.HasLocal
                    ? [Int32]
                    : _rejection == RejectedCandidate.OpenLocal
                        ? [CliTypeIdentity.GenericParameter(true, 0)]
                        : [],
                ExceptionRegions = _rejection == RejectedCandidate.ExceptionRegion
                    ? [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, null, null)]
                    : [],
            };
            return body;
        }

        private static ImmutableArray<CilInstruction> AggregateInstructions(
            AggregateWrapper wrapper) => wrapper switch
            {
                AggregateWrapper.Valid or AggregateWrapper.HasLocal =>
                [
                    new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                new(1, 2, CilOperation.LoadArgumentAddress, new CilOperand.Index(1)),
                new(2, 3, CilOperation.Call, new CilOperand.MethodInstance(CreateCaller())),
                new(3, 4, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(4, 5, CilOperation.Return, new CilOperand.None()),
            ],
                AggregateWrapper.WithConstant =>
                [
                    new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                new(1, 2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(2, 3, CilOperation.Call, new CilOperand.MethodInstance(CreateCaller())),
                new(3, 4, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(4, 5, CilOperation.Return, new CilOperand.None()),
            ],
                AggregateWrapper.NoAddress =>
                [
                    new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(CreateCaller())),
                new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(2, 3, CilOperation.Return, new CilOperand.None()),
            ],
                AggregateWrapper.ScalarAddress =>
                [
                    new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(1)),
                new(1, 2, CilOperation.Call, new CilOperand.MethodInstance(CreateCaller())),
                new(2, 3, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ],
                AggregateWrapper.UnsupportedOperation =>
                [
                    new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                new(1, 2, CilOperation.Pop, new CilOperand.None()),
                new(2, 3, CilOperation.Call, new CilOperand.MethodInstance(CreateCaller())),
                new(3, 4, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(4, 5, CilOperation.Return, new CilOperand.None()),
            ],
                AggregateWrapper.DifferentReturn =>
                [
                    new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                new(1, 2, CilOperation.Call, new CilOperand.MethodInstance(CreateCaller())),
                new(2, 3, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ],
                AggregateWrapper.NoCall =>
                [
                    new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                new(1, 2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(2, 3, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ],
                AggregateWrapper.BadAddressIndex =>
                [
                    new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(2)),
                new(1, 2, CilOperation.Call, new CilOperand.MethodInstance(CreateCaller())),
                new(2, 3, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ],
                AggregateWrapper.BadReturnIndex =>
                [
                    new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                new(1, 2, CilOperation.Call, new CilOperand.MethodInstance(CreateCaller())),
                new(2, 3, CilOperation.LoadArgument, new CilOperand.Index(2)),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ],
                _ => throw new ArgumentOutOfRangeException(nameof(wrapper)),
            };

        private static MethodInstanceModel CreateCaller()
        {
            var definition = new MethodDefinitionModel(
                new(Assembly, 0x06000001),
                new(Assembly, 0x02000001),
                "Caller",
                true,
                MethodSignatureModel.Create(CliValueKind.Void),
                1);
            return new(definition, Owner, [], definition.Signature);
        }

        private static CilOperand Operand(
            CilOperation operation,
            bool invalidTarget) => operation switch
            {
                CilOperation.Branch or
                CilOperation.BranchIfTrue or
                CilOperation.BranchIfFalse or
                CilOperation.BranchIfEqual or
                CilOperation.BranchIfNotEqual or
                CilOperation.BranchIfGreaterThanSigned or
                CilOperation.BranchIfGreaterThanUnsigned or
                CilOperation.BranchIfGreaterThanOrEqualSigned or
                CilOperation.BranchIfGreaterThanOrEqualUnsigned or
                CilOperation.BranchIfLessThanSigned or
                CilOperation.BranchIfLessThanUnsigned or
                CilOperation.BranchIfLessThanOrEqualSigned or
                CilOperation.BranchIfLessThanOrEqualUnsigned or
                CilOperation.Leave => new CilOperand.BranchTarget(invalidTarget ? 99 : 1),
                CilOperation.Call or
                CilOperation.CallVirtual or
                CilOperation.NewObject => new CilOperand.MethodInstance(CreateCaller()),
                _ => new CilOperand.None(),
            };
    }

    private sealed class UnusedManagedInliningBodyValidator :
        IManagedInliningBodyValidator
    {
        public StackDictionary Validate(
            CilMethodBody body) => throw new InvalidOperationException();
    }

    private sealed class UnusedMethodBodyReader : IMethodBodyReader, ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(
            MethodDefinitionModel method,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
            new CalleeMethodBodyReader(this).TryReadMethodBody(method, out body);

        public bool TryReadMethodBody(
            MethodInstanceModel method,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
            new CalleeMethodBodyReader(this).TryReadMethodBody(method, out body);

        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) =>
            throw new InvalidOperationException();

        public CilMethodBody ReadMethodBody(MethodInstanceModel method) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedMethodSpecializer : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedCalledMethodResolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            throw new InvalidOperationException();
    }
}
