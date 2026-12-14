// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/dotnet v11.0.101's src/runtime/src/libraries/System.Memory/tests/Span/Sort.cs (.NET 11.0.1).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.CoreLib.Tests;

// Sorting keys with their items through a struct comparer moves each item with its key, across the insertion-sort
// cutoff (16) and past it.
public sealed class PairedSpanSortTests
{
    [Test]
    [Arguments(16, false)]
    [Arguments(16, true)]
    [Arguments(17, false)]
    [Arguments(17, true)]
    [Arguments(499, false)]
    [Arguments(499, true)]
    public async Task StructComparerSortsItemsWithTheirKeys(int length, bool reverseInput)
    {
        int[] keys = Enumerable.Range(0, length).ToArray();
        if (reverseInput)
        {
            Array.Reverse(keys);
        }

        int[] items = keys.Select(key => key + length).ToArray();
        int[] expectedKeys = Enumerable.Range(0, length).ToArray();
        int[] expectedItems = expectedKeys.Select(key => key + length).ToArray();

        MemoryExtensions.Sort<int, int, StructIntComparer>(keys.AsSpan(), items.AsSpan(), new StructIntComparer());

        await Assert.That(keys.SequenceEqual(expectedKeys)).IsTrue();
        await Assert.That(items.SequenceEqual(expectedItems)).IsTrue();
    }

    private readonly struct StructIntComparer : IComparer<int>
    {
        public int Compare(int x, int y) => x.CompareTo(y);
    }
}
