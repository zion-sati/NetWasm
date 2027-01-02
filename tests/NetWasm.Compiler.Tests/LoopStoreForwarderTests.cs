// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

// The element shapes CIL allows that C# reaches only through inlining: a
// narrow element whose cached value its loads extend, nested loops over one
// element, and the bases, indices and addresses that keep a loop reading
// memory. LoopStoreForwardingCompilationTests covers the shapes C# writes,
// against desktop .NET.
public sealed class LoopStoreForwarderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Char = CliTypeIdentity.Primitive("char", CliValueKind.I4);

    // NonZeroAddress<int>(ref int), the mark a versioned loop's copy puts on an address it reads unchecked.
    private static readonly MethodInstanceModel NonZero = NonZeroMark();

    // InBoundsIndex<int>(int, int[]), the mark a versioned loop's copy puts on an index its test covered.
    private static readonly MethodInstanceModel InBounds = InBoundsMark();

    // Two counters and an index.
    private static readonly ImmutableArray<CliTypeIdentity> Locals = [Int32, Int32, Int32];

    public static TheoryData<string> ForwardedShapes() =>
        ["element updated in a loop", "char element updated in a loop", "nested loops over one element",
            "element updated through a marked address", "element at an argument index updated in a loop",
            "element updated at a marked index", "element stored a branch before the loop"];

    [Theory]
    [MemberData(nameof(ForwardedShapes))]
    public void ShapeKeepsTheElementInALocal(string shape)
    {
        var body = Shape(shape);

        var rewritten = Forwarder().Rewrite(body);

        Assert.NotSame(body, rewritten);
        Assert.True(rewritten.Locals.Length > body.Locals.Length);
        Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(rewritten));
    }

    // What the forwarder keeps keeps its call sites; what it writes in place of an access names no call.
    // An earlier pass may have given an instruction a line of its own, as the copy of a loop has.
    [Fact]
    public void WhatAnInstructionBecomesKeepsItsLine()
    {
        var body = Shape("element updated in a loop");
        body = body with
        {
            Instructions = [.. body.Instructions.Select(static instruction => instruction with { SequencePointOffset = 1000 + instruction.Offset })],
        };

        var rewritten = Forwarder().Rewrite(body);

        Assert.NotSame(body, rewritten);
        Assert.All(rewritten.Instructions, static instruction => Assert.Equal(1000 + instruction.SourceOffset, instruction.LineOffset));
    }

    [Fact]
    public void KeptInstructionsKeepTheirCallSites()
    {
        var body = CallSiteStamps.Stamp(Shape("element updated in a loop"));

        var rewritten = Forwarder().Rewrite(body);

        var copies = Enumerable.Range(0, body.Instructions.Length).Select(index => CallSiteStamps.Copies(body, rewritten, index)).ToArray();
        Assert.All(copies, count => Assert.InRange(count, 0, 1));
        Assert.Equal(1, copies[^1]);
        Assert.Contains(0, copies);
    }

    public static TheoryData<string> MemoryShapes() =>
    [
        "array argument reassigned in the loop", "index written after the entry access",
        "element of another width through its address", "address carried into the loop",
        "element at an address-taken argument index", "marked address from either of two branches",
        "marked index from either of two branches", "loop in code no entry reaches", "index left beneath a dup",
        "marked index left beneath a dup", "loop in a loop that starts the method",
        "loop that starts the method, which dead code jumps to", "element stored before two paths to the loop",
    ];

    [Theory]
    [MemberData(nameof(MemoryShapes))]
    public void ShapeKeepsReadingMemory(string shape)
    {
        var body = Shape(shape);

        Assert.Same(body, Forwarder().Rewrite(body));
    }

    private static CilMethodBody Shape(string shape) => shape switch
    {
        "element updated in a loop" => Body(code => code
            .SetElement(0, Int32, Zero)
            .Loop(0, inner => inner.BumpElement(0, Int32, Zero))),
        // The store after the inner loop comes before it only from the second pass on: the caller enters the first block too.
        "loop in a loop that starts the method" => Body(code => code
            .Label("start")
            .Loop(0, inner => inner.BumpElement(0, Int32, Zero))
            .SetElement(0, Int32, Zero)
            .Local(CilOperation.LoadArgument, 3).Branch(CilOperation.BranchIfTrue, "start")),
        // Only the store's block reaches the one before the loop.
        "element stored a branch before the loop" => Body(code => code
            .SetElement(0, Int32, Zero)
            .Local(CilOperation.LoadArgument, 3).Branch(CilOperation.BranchIfTrue, "end")
            .Loop(0, inner => inner.BumpElement(0, Int32, Zero))
            .Label("end")),
        // Two blocks reach the one before the loop, and the walk back goes by sole predecessors only.
        "element stored before two paths to the loop" => Body(code => code
            .SetElement(0, Int32, Zero)
            .Local(CilOperation.LoadArgument, 3).Branch(CilOperation.BranchIfTrue, "join")
            .Op(CilOperation.Nop)
            .Label("join").Loop(0, inner => inner.BumpElement(0, Int32, Zero))),
        // The store never runs.
        "loop that starts the method, which dead code jumps to" => Body(code => code
            .Label("start").BumpElement(0, Int32, Zero)
            .Local(CilOperation.LoadArgument, 3).Branch(CilOperation.BranchIfTrue, "start")
            .Return()
            .SetElement(0, Int32, Zero).Branch(CilOperation.Branch, "start")),
        // A copy's NonZeroAddress mark returns the address it marks: the update still reaches a[0].
        "element updated through a marked address" => Body(code => code
            .SetElement(0, Int32, Zero)
            .Loop(0, inner => inner.Address().Op(CilOperation.Call, new CilOperand.MethodInstance(NonZero)).Bump(Int32))),
        // A copy's InBoundsIndex mark returns the index it marks: the update still reaches a[i].
        "element updated at a marked index" => Body(code => code
            .SetElement(0, Int32, Argument)
            .Loop(0, inner => inner.BumpElement(0, Int32, Marked))),
        // The array and the mark's index cross a branch: producers are found within the store's block, so the store's
        // array has none there and the access is not known.
        "marked index from either of two branches" => Body(code => code
            .SetElement(0, Int32, Argument)
            .Loop(0, inner => inner.Local(CilOperation.LoadArgument, 0)
                .Local(CilOperation.LoadArgument, 3).Branch(CilOperation.BranchIfTrue, "other")
                .Local(CilOperation.LoadArgument, 3).Branch(CilOperation.Branch, "marked")
                .Label("other").Local(CilOperation.LoadArgument, 3)
                .Label("marked").Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(InBounds))
                .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(Int32)))),
        // The lower copy a dup leaves has no producer the walk names, so the store's index is not known.
        "index left beneath a dup" => Body(code => code
            .SetElement(0, Int32, Argument)
            .Loop(0, inner => inner.Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 3).Op(CilOperation.Duplicate)
                .Local(CilOperation.StoreLocal, 2).Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(Int32)))),
        // As above, the index under a mark: the walk back from the mark finds no producer of the index it marks.
        "marked index left beneath a dup" => Body(code => code
            .SetElement(0, Int32, Argument)
            .Loop(0, inner => inner.Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 3).Op(CilOperation.Duplicate)
                .Local(CilOperation.StoreLocal, 2).Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(InBounds))
                .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(Int32)))),
        "char element updated in a loop" => Body(code => code
            .SetElement(2, Char, Zero)
            .Loop(0, inner => inner.BumpElement(2, Char, Zero))),
        "nested loops over one element" => Body(code => code
            .SetElement(0, Int32, Zero)
            .Loop(0, outer => outer.SetElement(0, Int32, Zero).Loop(1, inner => inner.BumpElement(0, Int32, Zero)))),
        "element at an argument index updated in a loop" => Body(code => code
            .SetElement(0, Int32, Argument)
            .Loop(0, inner => inner.BumpElement(0, Int32, Argument))),
        // &i taken: a store through it may change the index, so the element the loop updates is not known.
        "element at an address-taken argument index" => Body(code => code
            .Local(CilOperation.LoadArgumentAddress, 3).Op(CilOperation.Pop)
            .SetElement(0, Int32, Argument)
            .Loop(0, inner => inner.BumpElement(0, Int32, Argument))),
        // The mark's address comes from one of two branches, so the walk back from the mark finds no one producer.
        "marked address from either of two branches" => Body(code => code
            .SetElement(0, Int32, Zero)
            .Loop(0, inner => inner.Local(CilOperation.LoadArgument, 3).Branch(CilOperation.BranchIfTrue, "other")
                .Address().Branch(CilOperation.Branch, "marked")
                .Label("other").Address()
                .Label("marked").Op(CilOperation.Call, new CilOperand.MethodInstance(NonZero)).Bump(Int32))),
        // A loop no entry reaches, behind two blocks that are each other's only predecessor: loops are found among the
        // reachable blocks only, so it is left as it is.
        "loop in code no entry reaches" => Body(code => code
            .Branch(CilOperation.Branch, "end")
            .Label("entry").Local(CilOperation.LoadArgument, 3).Branch(CilOperation.BranchIfTrue, "back")
            .Loop(0, inner => inner.BumpElement(0, Int32, Zero))
            .Return()
            .Label("back").Branch(CilOperation.Branch, "entry")
            .Label("end")),
        "array argument reassigned in the loop" => Body(code => code
            .SetElement(0, Int32, Zero)
            .Loop(0, inner => inner.BumpElement(0, Int32, Zero).Local(CilOperation.LoadArgument, 0)
                .Local(CilOperation.StoreArgument, 0))),
        // index = i; a[index] = 0; index = i + 1; then a[index] += 1 in the loop.
        "index written after the entry access" => Body(code => code
            .Local(CilOperation.LoadArgument, 3).Local(CilOperation.StoreLocal, 2)
            .SetElement(0, Int32, Index)
            .Local(CilOperation.LoadArgument, 3).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 2)
            .Loop(0, inner => inner.BumpElement(0, Int32, Index))),
        // Unsafe.As<long, int>(ref b[0]) += 1.
        "element of another width through its address" => Body(code => code
            .Loop(0, inner => inner.Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadInt32, 0)
                .Op(CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Int64)).Bump(Int32))),
        // Each iteration leaves the address the next one updates through.
        _ => Body(code => code
            .Address()
            .Loop(0, inner => inner.Bump(Int32).Address())
            .Op(CilOperation.Pop)),
    };

    private static CilBuilder Zero(CilBuilder code) => code.Op(CilOperation.LoadInt32, 0);

    private static MethodInstanceModel NonZeroMark()
    {
        var reference = CliTypeIdentity.ManagedByReference(Int32);
        var signature = new MethodSignatureModel(reference, [reference]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000099), new(Assembly, 0x02000002), "NonZeroAddress", true,
            signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "Test", "Marks", false), [Int32], signature);
    }

    private static MethodInstanceModel InBoundsMark()
    {
        var signature = new MethodSignatureModel(Int32, [Int32, CliTypeIdentity.SzArray(Int32)]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000098), new(Assembly, 0x02000002), "Of", true, signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "Test", "Marks", false), [Int32], signature);
    }

    private static CilBuilder Index(CilBuilder code) => code.Local(CilOperation.LoadLocal, 2);

    // InBoundsIndex.Of(i, a).
    private static CilBuilder Marked(CilBuilder code) =>
        code.Local(CilOperation.LoadArgument, 3).Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(InBounds));

    private static CilBuilder Argument(CilBuilder code) => code.Local(CilOperation.LoadArgument, 3);

    private static LoopStoreForwarder Forwarder()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var validator = Validator();
        return new(graphs, validator,
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())), new Program(),
            new NetWasm.Compiler.Analysis.StackDepthFitter(graphs, validator), enabled: true);
    }

    private static ITypedStackValidator Validator()
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    // static void Run(int[] a, long[] b, char[] c, int i): the code, then return.
    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
            CliTypeIdentity.SzArray(Int32), CliTypeIdentity.SzArray(Int64), CliTypeIdentity.SzArray(Char), Int32);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        return new(method, 8, [.. Locals.Select(local => local.StackKind)], write(new CilBuilder()).Return().Build())
        {
            LocalSignatureTypes = Locals,
        };
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository, IRuntimeIntrinsicRegistry
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == InBounds.Definition.Key ? RuntimeIntrinsic.InBoundsIndex : RuntimeIntrinsic.NonZeroAddress;
            return method == NonZero.Definition.Key || method == InBounds.Definition.Key;
        }
    }
}

// The element accesses the forwarder tests compose.
internal static class ElementCil
{
    extension(CilBuilder code)
    {
        // array[index] = 0.
        public CilBuilder SetElement(int array, CliTypeIdentity type, Func<CilBuilder, CilBuilder> index) =>
            index(code.Local(CilOperation.LoadArgument, array)).Op(CilOperation.LoadInt32, 0)
                .Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(type));

        // array[index] += 1, truncated to a char's width.
        public CilBuilder BumpElement(int array, CliTypeIdentity type, Func<CilBuilder, CilBuilder> index)
        {
            index(index(code.Local(CilOperation.LoadArgument, array)).Local(CilOperation.LoadArgument, array))
                .Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(type)).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add);
            if (type.CanonicalName == "primitive:char")
            {
                code.Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(16, true, false, false, false));
            }
            return code.Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(type));
        }

        // *address += 1, through the dup a compound assignment makes.
        public CilBuilder Bump(CliTypeIdentity type) => code.Op(CilOperation.Duplicate)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(type)).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(type));

        // &a[0].
        public CilBuilder Address() => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 0)
            .Op(CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4)));
    }
}
