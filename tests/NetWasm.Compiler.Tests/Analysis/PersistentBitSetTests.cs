// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Tests.Analysis;

// The set holds what a hash set holds through additions, removals of numbers and of ranges, and intersections, for one
// leaf, one level of nodes and three; a change that changes nothing gives back the set it was made on; and a range
// asked about or removed covers exactly its numbers.
public sealed class PersistentBitSetTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(2_048)]
    [InlineData(2_049)]
    [InlineData(2_500_000)]
    public void HoldsWhatAHashSetHolds(int capacity)
    {
        var random = new Random(capacity);
        var states = new List<(PersistentBitSet Set, HashSet<int> Model)> { (PersistentBitSet.Empty(capacity), []) };
        for (var step = 0; step < 3_000; step++)
        {
            var (set, model) = states[random.Next(states.Count)];
            var changed = new HashSet<int>(model);
            PersistentBitSet next;
            switch (random.Next(4))
            {
                case 0:
                    var added = Number(random, capacity);
                    changed.Add(added);
                    next = set.With(added);
                    break;
                case 1:
                    var dropped = Number(random, capacity);
                    changed.Remove(dropped);
                    next = set.Without(dropped);
                    break;
                case 2:
                    var (start, end) = Range(random, capacity);
                    var removed = new List<int>();
                    var (spared, sparedModel) = states[random.Next(states.Count)];
                    var spares = random.Next(2) == 0;
                    next = set.Without(start, end, removed, spares ? spared : null);
                    var expected = model.Where(number => number >= start && number < end && !(spares && sparedModel.Contains(number)))
                        .Order().ToArray();
                    Assert.Equal(expected, removed.Order());
                    changed.ExceptWith(expected);
                    break;
                default:
                    var (other, otherModel) = states[random.Next(states.Count)];
                    changed.IntersectWith(otherModel);
                    next = set.Intersect(other);
                    break;
            }
            Assert.Equal(changed.SetEquals(model), ReferenceEquals(next, set));
            states.Add((next, changed));
        }
        for (var check = 0; check < 2_000; check++)
        {
            var (set, model) = states[random.Next(states.Count)];
            var number = Number(random, capacity);
            Assert.Equal(model.Contains(number), set.Contains(number));
            var (start, end) = Range(random, capacity);
            Assert.Equal(model.Any(member => member >= start && member < end), set.Any(start, end));
        }
    }

    [Fact]
    public void AnEmptyRangeHoldsAndRemovesNothing()
    {
        var set = PersistentBitSet.Empty(5_000).With(0).With(4_999);
        var removed = new List<int>();

        Assert.False(set.Any(0, 0));
        Assert.Same(set, set.Without(4_999, 4_999, removed));
        Assert.Empty(removed);
    }

    // A few clusters of numbers, at the ends of leaves and nodes, so sets share some subtrees and differ in others.
    private static int Number(Random random, int capacity)
    {
        int[] anchors = [0, 63, 64, 2_047, 2_048, capacity / 2, capacity - 1];
        return Math.Clamp(anchors[random.Next(anchors.Length)] + random.Next(-2, 3), 0, capacity - 1);
    }

    private static (int Start, int End) Range(Random random, int capacity)
    {
        var (first, second) = (Number(random, capacity), Number(random, capacity));
        return (Math.Min(first, second), Math.Max(first, second) + random.Next(2));
    }
}
