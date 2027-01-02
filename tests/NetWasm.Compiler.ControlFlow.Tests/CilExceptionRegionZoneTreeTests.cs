// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests;

// The validator answers a body whose exception zones nest from the tree they form, and any other body from the zone
// sets around each offset. Both must give every body the same answer: the same diagnostic at the same offset, or none.
// Bodies come from a fixed seed: nested tries with catch, filter, finally and fault handlers (some sharing a try, some
// tries overlapping without nesting), instructions of one or two bytes, and branches, leaves and region terminators
// whose targets fall on an instruction, inside one, or outside the method.
public sealed class CilExceptionRegionZoneTreeTests
{
    private static readonly string[] TransferDiagnostics =
    [
        "endfilter appears outside an exception filter",
        "endfinally appears outside a finally or fault handler",
        "rethrow appears outside a catch handler",
        "return exits a protected exception region",
        "branch enters an exception filter",
        "branch crosses an exception-region boundary without leave",
        "leave originates in a filter, finally, or fault region",
        "leave target does not exit to an enclosing exception region",
    ];

    [Fact]
    public void TheZoneTreeAnswersEveryBodyAsTheZoneSetsDo()
    {
        var random = new Random(20261216);
        var outcomes = new Dictionary<string, int>();
        for (var sample = 0; sample < 20000; sample++)
        {
            var (body, methodEnd) = RandomBody(random);
            var tree = Outcome(body, methodEnd, nestedZones: true);
            var sets = Outcome(body, methodEnd, nestedZones: false);
            Assert.Equal(sets, tree);
            var key = tree.Message ?? "valid";
            outcomes[key] = outcomes.GetValueOrDefault(key) + 1;
        }

        // Every transfer check fires on some body, and some bodies pass, so the comparison covers each answer.
        Assert.True(outcomes.GetValueOrDefault("valid") > 500, Describe(outcomes));
        foreach (var diagnostic in TransferDiagnostics)
        {
            Assert.True(
                outcomes.Any(pair => pair.Key.Contains(diagnostic, StringComparison.Ordinal) && pair.Value >= 50),
                diagnostic + ": " + Describe(outcomes));
        }
    }

    // Nested catches checked by the zone tree cost work in proportion to the method, however deep: twice the depth
    // allocates about twice as much. The zone lists of each instruction grew with the depth, which made it quadratic.
    // The zone tree also answers which filter, finally or fault a transfer leaves, so nested filters and finallys are
    // bounded as catches are.
    [Theory]
    [InlineData(CilExceptionRegionKind.Catch)]
    [InlineData(CilExceptionRegionKind.Filter)]
    [InlineData(CilExceptionRegionKind.Finally)]
    public void DoublingTheNestingDepthAboutDoublesTheValidatorsWork(CilExceptionRegionKind kind)
    {
        var validator = CilExceptionRegionValidatorFactory.Create();
        Allocated(validator, kind, 16);
        var shallow = Least(validator, kind, 400);
        var deep = Least(validator, kind, 800);

        Assert.InRange((double)deep / shallow, 1.5, 2.5);
    }

    // The least of three validations at the depth: whatever else allocates on the thread while one runs only adds to
    // its count, so the least is the validator's own.
    private static long Least(ICilExceptionRegionValidator validator, CilExceptionRegionKind kind, int depth) =>
        Enumerable.Range(0, 3).Min(_ => Allocated(validator, kind, depth));

    private static long Allocated(ICilExceptionRegionValidator validator, CilExceptionRegionKind kind, int depth)
    {
        var (body, methodEnd) = Nested(kind, depth);
        var before = GC.GetAllocatedBytesForCurrentThread();
        validator.Validate(body, methodEnd);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // Try k (outermost 0) opens at k with a nop; tries d - 1 to 0 then close in turn, each with a leave past its handler
    // (a catch's leave or a finally's endfinally, after the endfilter of a filter's filter block) to the next
    // instruction, which is the leave that closes try k - 1; the method returns after the outermost handler.
    private static (CilMethodBody Body, int MethodEnd) Nested(CilExceptionRegionKind kind, int depth)
    {
        var instructions = new List<CilInstruction>();
        for (var level = 0; level < depth; level++) instructions.Add(I(level, CilOperation.Nop));
        var regions = new List<CilExceptionRegion>();
        var at = depth;
        for (var level = depth - 1; level >= 0; level--)
        {
            var filter = kind == CilExceptionRegionKind.Filter ? at + 1 : (int?)null;
            var handler = at + (filter is null ? 1 : 2);
            var next = handler + 1;
            instructions.Add(I(at, CilOperation.Leave, new CilOperand.BranchTarget(next)));
            if (filter is int start) instructions.Add(I(start, CilOperation.EndFilter));
            instructions.Add(kind == CilExceptionRegionKind.Finally
                ? I(handler, CilOperation.EndFinally)
                : I(handler, CilOperation.Leave, new CilOperand.BranchTarget(next)));
            regions.Add(new CilExceptionRegion(kind, level, at + 1 - level, handler, 1,
                kind == CilExceptionRegionKind.Catch ? TypeKey : null, filter));
            at = next;
        }
        instructions.Add(I(at, CilOperation.Return));
        return (Body(CliValueKind.Void, 1, [], [.. instructions]) with { ExceptionRegions = [.. regions] }, at + 1);
    }

    private static readonly ICilExceptionRegionValidator Tree = CilExceptionRegionValidatorFactory.Create();

    // The validator with every body's zones indexed as sets, nesting or not.
    private static readonly ICilExceptionRegionValidator Sets = new CilExceptionRegionValidator(
        new UnprotectedBodyValidator(),
        new ExceptionClauseValidator(),
        new ExceptionZoneIndexer(new ExceptionZoneLister(), new ZoneSetBuilder(), new ZoneSetBuilder()),
        new ExceptionRegionPlacementValidator(),
        new LocalAllocationPlacementValidator(),
        new ExceptionTransferValidator());

    private static (string? Message, int? Offset) Outcome(
        CilMethodBody body,
        int methodEnd,
        bool nestedZones)
    {
        try
        {
            (nestedZones ? Tree : Sets).Validate(body, methodEnd);
            return (null, null);
        }
        catch (CompilerException exception)
        {
            return (exception.Diagnostic.Message, exception.Diagnostic.IlOffset);
        }
    }

    private static string Describe(Dictionary<string, int> outcomes) =>
        string.Join("; ", outcomes.OrderByDescending(static pair => pair.Value).Select(static pair => $"{pair.Key} x{pair.Value}"));

    private static (CilMethodBody Body, int MethodEnd) RandomBody(Random random)
    {
        var count = random.Next(8, 48);
        var sizes = Enumerable.Range(0, count).Select(_ => random.Next(4) == 0 ? 2 : 1).ToArray();
        var offsets = new int[count + 1];
        for (var index = 0; index < count; index++) offsets[index + 1] = offsets[index] + sizes[index];
        var operations = new CilOperation[count];
        var terminators = new Dictionary<int, CilOperation>();
        var regions = new List<CilExceptionRegion>();
        Nest(random, 0, count, 0, offsets, regions, terminators);
        if (random.Next(6) == 0 && regions.Count > 0)
        {
            // A try that overlaps another without nesting.
            var first = random.Next(count - 2);
            var end = random.Next(first + 1, count - 1);
            regions.Add(new CilExceptionRegion(
                CilExceptionRegionKind.Fault, offsets[first], offsets[end] - offsets[first],
                offsets[end], offsets[end + 1] - offsets[end], null, null));
            terminators[end] = CilOperation.EndFinally;
        }

        var instructions = new CilInstruction[count];
        for (var index = 0; index < count; index++)
        {
            var operation = terminators.TryGetValue(index, out var terminator) && random.Next(8) != 0
                ? terminator
                : RandomOperation(random);
            CilOperand operand = operation is CilOperation.Branch or CilOperation.Leave
                ? new CilOperand.BranchTarget(RandomTarget(random, offsets, index))
                : new CilOperand.None();
            instructions[index] = new CilInstruction(offsets[index], offsets[index + 1], operation, operand)
            {
                Suspends = operation == CilOperation.Return && random.Next(3) == 0,
            };
        }
        var body = Body(CliValueKind.Void, 1, [], instructions) with { ExceptionRegions = [.. regions] };
        return (body, offsets[count]);
    }

    // Protected groups over the instructions [first, end): each a try followed by its handlers (a filter before a
    // filter handler), with more groups nested inside a try or a handler.
    private static void Nest(
        Random random,
        int first,
        int end,
        int depth,
        int[] offsets,
        List<CilExceptionRegion> regions,
        Dictionary<int, CilOperation> terminators)
    {
        var at = first;
        while (depth < 6 && end - at >= 3 && random.Next(3) != 0)
        {
            var start = random.Next(at, end - 2);
            var tryEnd = random.Next(start + 1, end - 1);
            var tryOffset = offsets[start];
            var tryLength = offsets[tryEnd] - tryOffset;
            Nest(random, start, tryEnd, depth + 1, offsets, regions, terminators);
            var handlerStart = tryEnd;
            var clauses = random.Next(1, 3);
            for (var clause = 0; clause < clauses && end - handlerStart >= 1; clause++)
            {
                var kind = (CilExceptionRegionKind)random.Next(4);
                int? filterOffset = null;
                if (kind == CilExceptionRegionKind.Filter)
                {
                    if (end - handlerStart < 2) break;
                    var filterEnd = random.Next(handlerStart + 1, end);
                    filterOffset = offsets[handlerStart];
                    terminators[filterEnd - 1] = CilOperation.EndFilter;
                    handlerStart = filterEnd;
                    if (handlerStart >= end) break;
                }
                var handlerEnd = random.Next(handlerStart + 1, Math.Min(end, handlerStart + 8) + 1);
                Nest(random, handlerStart, handlerEnd, depth + 1, offsets, regions, terminators);
                terminators[handlerEnd - 1] = kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault
                    ? CilOperation.EndFinally
                    : CilOperation.Leave;
                regions.Add(new CilExceptionRegion(
                    kind, tryOffset, tryLength, offsets[handlerStart], offsets[handlerEnd] - offsets[handlerStart],
                    kind == CilExceptionRegionKind.Catch ? TypeKey : null, filterOffset));
                handlerStart = handlerEnd;
                if (kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault) break;
            }
            at = handlerStart;
        }
    }

    // Mostly code that transfers nowhere, so that some bodies pass; region terminators are rare outside the ends of
    // their regions, where Nest places them.
    private static CilOperation RandomOperation(Random random) => random.Next(100) switch
    {
        < 10 => CilOperation.Branch,
        < 20 => CilOperation.Leave,
        < 23 => CilOperation.Return,
        < 26 => CilOperation.Throw,
        < 27 => CilOperation.EndFinally,
        < 28 => CilOperation.EndFilter,
        < 29 => CilOperation.Rethrow,
        _ => CilOperation.Nop,
    };

    // Often a nearby instruction, which is likelier to lie in the same zones; sometimes inside an instruction or outside
    // the method.
    private static int RandomTarget(Random random, int[] offsets, int source) => random.Next(20) switch
    {
        0 => offsets[^1] + random.Next(0, 3),
        1 => -1,
        2 or 3 => offsets[random.Next(offsets.Length - 1)] + 1,
        < 12 => offsets[Math.Clamp(source + random.Next(-3, 4), 0, offsets.Length - 2)],
        _ => offsets[random.Next(offsets.Length - 1)],
    };
}
