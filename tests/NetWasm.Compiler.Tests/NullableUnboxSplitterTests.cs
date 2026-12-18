// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class NullableUnboxSplitterTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Named(Assembly, "System", "Object", isValueType: false);
    private static readonly CliTypeIdentity Nullable = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [Int32]);

    // Every expanded local split: the replacer's result for the expanded body is kept.
    [Fact]
    public void AnExpansionWhoseLocalSplitsIsKept()
    {
        var body = Body();
        var expander = new Expander(1, 4);
        var replacer = new Replacer(expanded => Leave(expanded, expander, []));

        var result = new NullableUnboxSplitter(expander, replacer).Rewrite(body);

        Assert.Equal([[1, 4]], expander.Chosen);
        Assert.Same(replacer.Results.Single(), result);
    }

    // A local the replacer leaves whole keeps its value in memory: with no other unbox, nothing is expanded and the
    // replacer splits the body as it was.
    [Fact]
    public void AnUnboxWhoseLocalStaysWholeIsNotExpanded()
    {
        var body = Body();
        var expander = new Expander(1);
        var replacer = new Replacer(expanded => Leave(expanded, expander, [1]));

        var result = new NullableUnboxSplitter(expander, replacer).Rewrite(body);

        Assert.Equal(2, replacer.Bodies.Count);
        Assert.Same(body, replacer.Bodies[1]);
        Assert.Same(replacer.Results[1], result);
    }

    // A split local's value built whole for a return or a call's argument, which the conventions carry in lanes,
    // keeps the expansion.
    [Fact]
    public void AValueBuiltWholeForACallKeepsItsExpansion()
    {
        var expander = new Expander(1);
        var replacer = new Replacer(expanded => Whole(Leave(expanded, expander, []), Nullable));

        var result = new NullableUnboxSplitter(expander, replacer).Rewrite(Body());

        Assert.Same(replacer.Results.Single(), result);
    }

    // A struct T's value is read into a local of its own, which must split as well: where it stays whole, a copy out of
    // the box fills it in memory, and the unbox stays as it was.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStructValueIsExpandedOnlyWhereItsOwnLocalSplitsToo(bool payloadSplits)
    {
        var body = Body();
        var expander = new Expander(1) { WithPayload = true };
        var replacer = new Replacer(expanded => Leave(expanded, expander, [], payloadSplits));

        var result = new NullableUnboxSplitter(expander, replacer).Rewrite(body);

        Assert.Equal(payloadSplits ? 1 : 2, replacer.Bodies.Count);
        Assert.Same(payloadSplits ? replacer.Results[0] : replacer.Results[1], result);
        if (!payloadSplits) Assert.Same(body, replacer.Bodies[1]);
    }

    // Of two unboxes, only the one whose local splits stays expanded: a second try expands only that one.
    [Fact]
    public void OnlyTheUnboxesThatSplitStayExpanded()
    {
        var expander = new Expander(1, 4);
        var replacer = new Replacer(expanded => Leave(expanded, expander, [1]));

        var result = new NullableUnboxSplitter(expander, replacer).Rewrite(Body());

        Assert.Equal([[1, 4], [4]], expander.Chosen);
        Assert.Equal(2, replacer.Bodies.Count);
        Assert.Same(replacer.Results[1], result);
    }

    // When one of those then stays whole as well, none is expanded.
    [Fact]
    public void WhenTheSecondTryStaysWholeNoneIsExpanded()
    {
        var body = Body();
        var expander = new Expander(1, 4);
        var replacer = new Replacer(expanded => Leave(expanded, expander, expander.Chosen.Count == 1 ? [1] : [4]));

        var result = new NullableUnboxSplitter(expander, replacer).Rewrite(body);

        Assert.Equal([[1, 4], [4]], expander.Chosen);
        Assert.Equal(3, replacer.Bodies.Count);
        Assert.Same(body, replacer.Bodies[2]);
        Assert.Same(replacer.Results[2], result);
    }

    // A body with no unbox to expand goes to the replacer once, as it is.
    [Fact]
    public void ABodyWithNothingToExpandIsOnlySplit()
    {
        var body = Body();
        var replacer = new Replacer(static expanded => expanded);

        var result = new NullableUnboxSplitter(new Expander(), replacer).Rewrite(body);

        Assert.Same(body, Assert.Single(replacer.Bodies));
        Assert.Same(body, result);
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        var replacer = new Replacer(static body => body);
        Assert.Throws<ArgumentNullException>(() => new NullableUnboxSplitter(null!, replacer));
        Assert.Throws<ArgumentNullException>(() => new NullableUnboxSplitter(new Expander(), null!));
        Assert.Throws<ArgumentNullException>(() => new NullableUnboxSplitter(new Expander(), replacer).Rewrite(null!));
    }

    // static int Run(object o), with one local of Nullable<int>, unboxing at instructions 1 and 4.
    private static CilMethodBody Body()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(Int32, Object), 1);
        return new(method, 2, [CliValueKind.ValueType], new CilBuilder().Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.UnboxAny, new CilOperand.TypeIdentity(Nullable)).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.UnboxAny, new CilOperand.TypeIdentity(Nullable))
            .Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadInt32, 0).Return().Build())
        {
            LocalSignatureTypes = [Nullable],
        };
    }

    // The expanded body with only the reads of the locals of the unboxes at the given instructions left in it, as the
    // replacer leaves a local it does not split, and the reads of their values' locals unless those split.
    private static CilMethodBody Leave(CilMethodBody expanded, Expander expander, int[] whole, bool payloadsSplit = true)
    {
        var dropped = expander.Expanded.Where(unbox => !whole.Contains(unbox.Unbox))
            .SelectMany(unbox => payloadsSplit && unbox.Payload is { } payload ? [unbox.Local, payload] : new[] { unbox.Local })
            .ToHashSet();
        return Renumbered(expanded, [.. expanded.Instructions.Where(instruction =>
            instruction is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } ||
            !dropped.Contains(local))]);
    }

    // The body with a temporary of the type added and read, as the replacer builds a split value whole for a call.
    private static CilMethodBody Whole(CilMethodBody body, CliTypeIdentity type) =>
        Renumbered(body with
        {
            Locals = body.Locals.Add(CliValueKind.ValueType),
            LocalSignatureTypes = body.LocalSignatureTypes.Add(type),
        }, [.. body.Instructions, new(0, 0, CilOperation.LoadLocal, new CilOperand.Index(body.Locals.Length))]);

    private static CilMethodBody Renumbered(CilMethodBody body, IEnumerable<CilInstruction> instructions) =>
        body with
        {
            Instructions = [.. instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })],
        };

    // Expands the unboxes at its instructions that the caller chooses, each into a new local of Nullable<int> (and with
    // WithPayload one for its value) that the body then reads, and records each choice.
    private sealed class Expander(params int[] unboxes) : INullableUnboxExpander
    {
        public bool WithPayload { get; init; }

        public List<int[]> Chosen { get; } = [];

        public ImmutableArray<(int Unbox, int Local, int? Payload)> Expanded { get; private set; } = [];

        public CilMethodBody Rewrite(CilMethodBody body, Func<int, bool> expands, out ImmutableArray<(int Unbox, int Local, int? Payload)> expanded)
        {
            var chosen = unboxes.Where(expands).ToArray();
            Chosen.Add(chosen);
            var width = WithPayload ? 2 : 1;
            Expanded = expanded = [.. chosen.Select((unbox, index) =>
                (unbox, body.Locals.Length + index * width, WithPayload ? body.Locals.Length + index * width + 1 : (int?)null))];
            if (chosen.Length == 0) return body;
            var added = chosen.Length * width;
            return Renumbered(body with
            {
                Locals = body.Locals.AddRange(Enumerable.Repeat(CliValueKind.ValueType, added)),
                LocalSignatureTypes = body.LocalSignatureTypes.AddRange(Enumerable.Repeat(Nullable, added)),
            }, [.. body.Instructions, .. Expanded.SelectMany(static unbox => unbox.Payload is { } payload ? [unbox.Local, payload] : new[] { unbox.Local })
                .Select(static local => new CilInstruction(0, 0, CilOperation.LoadLocal, new CilOperand.Index(local)))]);
        }
    }

    private sealed class Replacer(Func<CilMethodBody, CilMethodBody> rewrite) : IStructLocalScalarReplacer
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public List<CilMethodBody> Results { get; } = [];

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Bodies.Add(body);
            var result = rewrite(body);
            Results.Add(result);
            return result;
        }
    }
}
