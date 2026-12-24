// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A pure Math call of values the loop does not change moves ahead of the loop's
// entry jump; its arguments may combine constants, unwritten locals and
// arguments, floating division and other pure calls. The near misses stay.
public sealed class LoopInvariantCallHoisterComposedTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly CliTypeIdentity Float64 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly CliTypeIdentity Float32 = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly MethodInstanceModel Sqrt = Method("System", "Math", "Sqrt", Float64);
    private static readonly MethodInstanceModel SqrtF = Method("System", "MathF", "Sqrt", Float32);
    private static readonly MethodInstanceModel Pow = Method("System", "Math", "Pow", Float64, parameters: 2);

    public static TheoryData<string, bool> Shapes() => new()
    {
        { "argument", true },
        { "floating division of a local", true },
        { "floating division of a float constant", true },
        { "floating division of a converted value", true },
        { "floating division of a double conversion", true },
        { "floating division of an argument", true },
        { "floating division of a pure call", true },
        { "floating division of a sum", true },
        { "floating division of a quotient", true },
        { "nested pure call", true },
        { "single precision", true },
        { "instance method argument", true },
        { "integer division", false },
        { "division of an unknown local", false },
        { "division of a missing argument", false },
        { "written argument", false },
        { "sum through a duplicate", false },
        { "pure call of a pure call of a written local", false },
        { "arguments from before the loop", false },
        // The inner power reads a local the loop writes, so the outer one, whose last argument it is, stays too.
        { "power of a power of a written local", false },
        // Both arms of a conditional land at the root: the arm before it is only one way there.
        { "root of a conditional", false },
        // A branch from before the loop lands in its body, so the value computed ahead of the entry jump would not be
        // ready on that way in.
        { "jump into the body from outside", false },
    };

    // A hoister that is off, or a body with no pure call to move, comes back as it was.
    [Fact]
    public void ADisabledHoisterLeavesTheBodyAlone()
    {
        var body = Shape("floating division of a pure call");

        Assert.Same(body, LoopInvariantCallHoisterFactory.Create(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
            new RoslynLoopFinder(), new WrittenSlotFinder(), enabled: false).Rewrite(body));
    }

    [Fact]
    public void ABodyWithoutAPureCallIsLeftAlone()
    {
        var body = Shape("integer division");
        var withoutCalls = body with { Instructions = [.. body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Call)] };

        Assert.Same(withoutCalls, LoopInvariantCallHoisterFactory.Create(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
            new RoslynLoopFinder(), new WrittenSlotFinder(), enabled: true).Rewrite(withoutCalls));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EveryCollaboratorIsRequired(int missing)
    {
        object?[] collaborators = [new OperandCalledMethodResolver(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(), new WrittenSlotFinder()];
        collaborators[missing] = null;

        Assert.Throws<ArgumentNullException>(() => LoopInvariantCallHoisterFactory.Create((ICalledMethodResolver)collaborators[0]!, (IPureMathCallClassifier)collaborators[1]!,
            (IMethodBranchLayoutReader)collaborators[2]!, (IRoslynLoopFinder)collaborators[3]!, (IWrittenSlotFinder)collaborators[4]!, enabled: true));
    }

    // The hoisted call is the call of the program as read: it keeps its site, as its arguments keep theirs.
    [Fact]
    public void AHoistedCallKeepsItsCallSite()
    {
        var body = CallSiteStamps.Stamp(Shape("floating division of a pure call"));

        var rewritten = LoopInvariantCallHoisterFactory.Create(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(), new WrittenSlotFinder(), enabled: true).Rewrite(body);

        Assert.NotSame(body, rewritten);
        Assert.All(Enumerable.Range(0, body.Instructions.Length), index => Assert.Equal(1, CallSiteStamps.Copies(body, rewritten, index)));
    }

    // Nested pure calls move as one window, ahead of the loop, into one local; a call of a value the loop changes stays,
    // with the pure call in its arguments moved.
    [Theory]
    [InlineData("nested pure call", 2, 0, 1)]
    [InlineData("floating division of a pure call", 2, 0, 1)]
    [InlineData("pure call of a sum with a pure call", 3, 0, 1)]
    [InlineData("pure call of a written local and a pure call", 1, 1, 1)]
    [InlineData("pure calls side by side", 2, 0, 2)]
    [InlineData("nested pure calls beside a pure call", 3, 0, 2)]
    [InlineData("power of a written local and a root in an inner loop", 1, 1, 1)]
    public void NestedPureCallsMoveWithTheOutermost(string shape, int movedCalls, int keptCalls, int newLocals)
    {
        var body = Shape(shape);

        var rewritten = LoopInvariantCallHoisterFactory.Create(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
            new RoslynLoopFinder(), new WrittenSlotFinder(), enabled: true).Rewrite(body);

        var jump = rewritten.Instructions.ToList().FindIndex(static instruction => instruction.Operation == CilOperation.Branch);
        Assert.Equal(movedCalls, rewritten.Instructions.Take(jump).Count(static instruction => instruction.Operation == CilOperation.Call));
        Assert.Equal(keptCalls, rewritten.Instructions.Skip(jump).Count(static instruction => instruction.Operation == CilOperation.Call));
        Assert.Equal(body.Locals.Length + newLocals, rewritten.Locals.Length);
    }

    // Windows side by side move in the order they had, each into its own local.
    [Fact]
    public void WindowsSideBySideMoveInTheirOrder()
    {
        var body = Shape("nested pure calls beside a pure call");

        var rewritten = LoopInvariantCallHoisterFactory.Create(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
            new RoslynLoopFinder(), new WrittenSlotFinder(), enabled: true).Rewrite(body);

        var jump = rewritten.Instructions.ToList().FindIndex(static instruction => instruction.Operation == CilOperation.Branch);
        Assert.Equal(
            [CilOperation.LoadInt32, CilOperation.StoreLocal, CilOperation.LoadArgument, CilOperation.Call, CilOperation.Call,
                CilOperation.StoreLocal, CilOperation.LoadArgument, CilOperation.Call, CilOperation.StoreLocal],
            rewritten.Instructions.Take(jump).Select(static instruction => instruction.Operation));
        Assert.Equal([0, 2, 3], rewritten.Instructions.Take(jump)
            .Where(static instruction => instruction.Operation == CilOperation.StoreLocal)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value));
    }

    // Pow(i, Sqrt(x)) in an inner loop, with i the outer loop's: the outer loop moves the root, which it does not
    // change; the inner loop, which does not change i either, then moves the power ahead of its own entry, reading the
    // root's local. The root may come first or last.
    [Theory]
    [InlineData("power of an outer local and a root in an inner loop",
        "LoadLocal:0 ConvertFloat64 LoadLocal:3 Call StoreLocal:4")]
    [InlineData("power of a root and an outer local in an inner loop",
        "LoadLocal:3 LoadLocal:0 ConvertFloat64 Call StoreLocal:4")]
    public void AnInnerLoopMovesACallOfAnOuterLoopsValueAndItsMovedCall(string shape, string innerPrefix)
    {
        var body = Shape(shape);

        var rewritten = LoopInvariantCallHoisterFactory.Create(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
            new RoslynLoopFinder(), new WrittenSlotFinder(), enabled: true).Rewrite(body);

        Assert.Equal(
            "LoadInt32 StoreLocal:0 LoadArgument:0 Call StoreLocal:3 Branch LoadInt32 StoreLocal:2 " +
            $"{innerPrefix} Branch LoadLocal:4 Pop " +
            "LoadLocal:2 LoadInt32 Add StoreLocal:2 LoadLocal:2 LoadInt32 BranchIfLessThanSigned " +
            "LoadLocal:0 LoadInt32 Add StoreLocal:0 LoadLocal:0 LoadInt32 BranchIfLessThanSigned Return",
            string.Join(' ', rewritten.Instructions.Select(static instruction => instruction.Operand is CilOperand.Index index
                ? $"{instruction.Operation}:{index.Value}"
                : instruction.Operation.ToString())));
        Assert.Equal(body.Locals.Length + 2, rewritten.Locals.Length);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void HoistsOnlyPureCallsOfLoopInvariantValues(string shape, bool hoisted)
    {
        var body = Shape(shape);

        var rewritten = LoopInvariantCallHoisterFactory.Create(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(), new WrittenSlotFinder(), enabled: true).Rewrite(body);

        Assert.Equal(hoisted, !ReferenceEquals(body, rewritten));
        if (hoisted)
        {
            var jump = rewritten.Instructions.ToList().FindIndex(static instruction => instruction.Operation == CilOperation.Branch);
            Assert.Contains(rewritten.Instructions.Take(jump), static instruction => instruction.Operation == CilOperation.Call);
        }
    }

    private static CilMethodBody Shape(string shape) => shape switch
    {
        "argument" => Loop([Arg(0), Call(Sqrt)]),
        "floating division of a local" => Loop([Local(1), Local(1), I(CilOperation.Divide), Call(Sqrt)]),
        "floating division of a float constant" => Loop([F4(2), F4(3), I(CilOperation.Divide), I(CilOperation.ConvertFloat64), Call(Sqrt)]),
        "floating division of a converted value" => Loop([F4(3), Arg(0), I(CilOperation.ConvertFloat32), I(CilOperation.Divide),
            I(CilOperation.ConvertFloat64), Call(Sqrt)]),
        "floating division of a double conversion" => Loop([Arg(0), Arg(0), I(CilOperation.ConvertFloat64), I(CilOperation.Divide), Call(Sqrt)]),
        "floating division of an argument" => Loop([Arg(0), Arg(0), I(CilOperation.Divide), Call(Sqrt)]),
        "floating division of a pure call" => Loop([Arg(0), Arg(0), Call(Sqrt), I(CilOperation.Divide), Call(Sqrt)]),
        "floating division of a sum" => Loop([Arg(0), Arg(0), Arg(0), I(CilOperation.Add), I(CilOperation.Negate), I(CilOperation.Divide), Call(Sqrt)]),
        "floating division of a quotient" => Loop([Arg(0), Arg(0), Arg(0), I(CilOperation.Divide), I(CilOperation.Divide), Call(Sqrt)]),
        "nested pure call" => Loop([Arg(0), Call(Sqrt), Call(Sqrt)]),
        "pure calls side by side" => Loop([Arg(0), Call(Sqrt), Arg(0), Call(Sqrt), I(CilOperation.Add)]),
        "nested pure calls beside a pure call" => Loop([Arg(0), Call(Sqrt), Call(Sqrt), Arg(0), Call(Sqrt), I(CilOperation.Add)]),
        "pure call of a sum with a pure call" => Loop([Arg(0), Call(Sqrt), Arg(0), Call(Sqrt), I(CilOperation.Add), Call(Sqrt)]),
        "pure call of a written local and a pure call" => Loop([Arg(0), Call(Sqrt), Local(1), I(CilOperation.Add), Call(Sqrt),
            I(CilOperation.Duplicate), I(CilOperation.StoreLocal, new CilOperand.Index(1))]),
        "single precision" => Loop([F4(2), Call(SqrtF), I(CilOperation.ConvertFloat64)]),
        "instance method argument" => Loop([Arg(1), Arg(1), I(CilOperation.Divide), Call(Sqrt)], isStatic: false),
        "integer division" => Loop([I(CilOperation.LoadInt32, 6), I(CilOperation.LoadInt32, 3), I(CilOperation.Divide),
            I(CilOperation.ConvertFloat64), Call(Sqrt)]),
        "division of an unknown local" => Loop([Local(1), Local(9), I(CilOperation.Divide), Call(Sqrt)]),
        "division of a missing argument" => Loop([Arg(0), Arg(5), I(CilOperation.Divide), Call(Sqrt)]),
        "written argument" => Loop([Arg(0), Call(Sqrt), I(CilOperation.StoreArgument, new CilOperand.Index(0))]),
        "sum through a duplicate" => Loop([Arg(0), I(CilOperation.Duplicate), I(CilOperation.Add), Call(Sqrt)]),
        "pure call of a pure call of a written local" => Loop([Local(1), Call(Sqrt), Call(Sqrt), I(CilOperation.Duplicate),
            I(CilOperation.StoreLocal, new CilOperand.Index(1))]),
        // The outer loop moves the root; the inner loop then finds it moved under the power, which stays.
        "power of a written local and a root in an inner loop" => NestedLoops([Local(1), Arg(0), Call(Sqrt), Call(Pow),
            I(CilOperation.Duplicate), I(CilOperation.StoreLocal, new CilOperand.Index(1))]),
        "power of an outer local and a root in an inner loop" => NestedLoops([Local(0), I(CilOperation.ConvertFloat64), Arg(0),
            Call(Sqrt), Call(Pow)]),
        "power of a root and an outer local in an inner loop" => NestedLoops([Arg(0), Call(Sqrt), Local(0),
            I(CilOperation.ConvertFloat64), Call(Pow)]),
        "jump into the body from outside" => Loop([Arg(0), Call(Sqrt)], entry: true),
        "power of a power of a written local" => Loop([Arg(0), Local(1), Arg(1), Call(Pow), Call(Pow),
            I(CilOperation.Duplicate), I(CilOperation.StoreLocal, new CilOperand.Index(1))]),
        // The body starts at 3: i ? Arg(1) : Arg(0), then the root.
        "root of a conditional" => Loop([Local(0), I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(7)), Arg(0),
            I(CilOperation.Branch, new CilOperand.BranchTarget(8)), Arg(1), Call(Sqrt)]),
        _ => Loop([Call(Sqrt)]),
    };

    // i = 0; goto test; start: body; pop; i = i + 1; test: if (i < 10) goto start; return. With entry, a branch ahead
    // of the loop lands at start too.
    private static CilMethodBody Loop(CilInstruction[] body, bool isStatic = true, bool entry = false)
    {
        var code = new List<CilInstruction>();
        if (entry)
        {
            code.AddRange([I(CilOperation.LoadInt32, 1), I(CilOperation.BranchIfTrue)]);
        }
        code.AddRange([I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, new CilOperand.Index(0))]);
        var jump = code.Count;
        code.Add(I(CilOperation.Branch));
        var start = code.Count;
        code.AddRange(body);
        code.Add(I(CilOperation.Pop));
        code.AddRange([Local(0), I(CilOperation.LoadInt32, 1), I(CilOperation.Add), I(CilOperation.StoreLocal, new CilOperand.Index(0))]);
        var test = code.Count;
        code.AddRange([Local(0), I(CilOperation.LoadInt32, 10), new(0, 0, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(start))]);
        code.Add(I(CilOperation.Return));
        code[jump] = code[jump] with { Operand = new CilOperand.BranchTarget(test) };
        if (entry)
        {
            code[1] = code[1] with { Operand = new CilOperand.BranchTarget(start) };
        }
        var instructions = code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })
            .ToImmutableArray();
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), Float64, Float64);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", isStatic, signature, 1);
        return new(method, 4, [CliValueKind.I4, CliValueKind.F8], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.Primitive("i4", CliValueKind.I4), Float64],
        };
    }

    // i = 0; goto outer; outerStart: j = 0; goto inner; innerStart: body; pop; j = j + 1; inner: if (j < 10) goto
    // innerStart; i = i + 1; outer: if (i < 10) goto outerStart; return.
    private static CilMethodBody NestedLoops(CilInstruction[] body)
    {
        var code = new List<CilInstruction>();
        code.AddRange([I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, new CilOperand.Index(0))]);
        var outerJump = code.Count;
        code.Add(I(CilOperation.Branch));
        var outerStart = code.Count;
        code.AddRange([I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, new CilOperand.Index(2))]);
        var innerJump = code.Count;
        code.Add(I(CilOperation.Branch));
        var innerStart = code.Count;
        code.AddRange(body);
        code.Add(I(CilOperation.Pop));
        code.AddRange([Local(2), I(CilOperation.LoadInt32, 1), I(CilOperation.Add), I(CilOperation.StoreLocal, new CilOperand.Index(2))]);
        var innerTest = code.Count;
        code.AddRange([Local(2), I(CilOperation.LoadInt32, 10), I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(innerStart))]);
        code.AddRange([Local(0), I(CilOperation.LoadInt32, 1), I(CilOperation.Add), I(CilOperation.StoreLocal, new CilOperand.Index(0))]);
        var outerTest = code.Count;
        code.AddRange([Local(0), I(CilOperation.LoadInt32, 10), I(CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(outerStart))]);
        code.Add(I(CilOperation.Return));
        code[outerJump] = I(CilOperation.Branch, new CilOperand.BranchTarget(outerTest));
        code[innerJump] = I(CilOperation.Branch, new CilOperand.BranchTarget(innerTest));
        var instructions = code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })
            .ToImmutableArray();
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), Float64, Float64);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        return new(method, 4, [CliValueKind.I4, CliValueKind.F8, CliValueKind.I4], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.Primitive("i4", CliValueKind.I4), Float64, CliTypeIdentity.Primitive("i4", CliValueKind.I4)],
        };
    }

    private static CilInstruction I(CilOperation operation, CilOperand? operand = null) =>
        new(0, 0, operation, operand ?? new CilOperand.None());

    private static CilInstruction I(CilOperation operation, int value) => I(operation, new CilOperand.ConstantI4(value));

    private static CilInstruction F4(float value) => I(CilOperation.LoadFloat32, new CilOperand.ConstantF4(value));

    private static CilInstruction Arg(int index) => I(CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction Local(int index) => I(CilOperation.LoadLocal, new CilOperand.Index(index));

    private static CilInstruction Call(MethodInstanceModel method) => I(CilOperation.Call, new CilOperand.MethodInstance(method));

    private static MethodInstanceModel Method(string ns, string type, string name, CliTypeIdentity value, int parameters = 1)
    {
        var signature = MethodSignatureModel.Create(value, [.. Enumerable.Repeat(value, parameters)]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), name, true, signature, 1);
        // System's types are CoreLib's, as in a program.
        return new(definition, CliTypeIdentity.Named(ns == "System" ? CoreLib : Assembly, ns, type, isValueType: false), [], signature);
    }

    private sealed class OperandCalledMethodResolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }
}
