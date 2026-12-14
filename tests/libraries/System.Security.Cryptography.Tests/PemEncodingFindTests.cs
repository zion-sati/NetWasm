// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/dotnet v11.0.101's src/runtime/src/libraries/System.Security.Cryptography/tests/
// PemEncodingFindTests.cs (.NET 11.0.1).

using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Security.Cryptography.Tests;

public enum PemFinder
{
    Find,
    TryFind,
    FindUtf8,
    TryFindUtf8,
}

// A pre-encapsulation boundary with an empty label that prefixes another, and a post-encapsulation boundary whose
// label runs into the next boundary, locate the PEM that follows them; each case runs through all four finders.
public sealed class PemEncodingFindTests
{
    [Test]
    [Arguments(PemFinder.Find)]
    [Arguments(PemFinder.TryFind)]
    [Arguments(PemFinder.FindUtf8)]
    [Arguments(PemFinder.TryFindUtf8)]
    public async Task EmptyPreebPrefixed(PemFinder finder) => await AssertPemFound(
        finder,
        "-----BEGIN -----BEGIN TEST-----\nZm9v\n-----END TEST-----",
        expectedLocation: 11..55,
        expectedBase64: 32..36,
        expectedLabel: 22..26);

    [Test]
    [Arguments(PemFinder.Find)]
    [Arguments(PemFinder.TryFind)]
    [Arguments(PemFinder.FindUtf8)]
    [Arguments(PemFinder.TryFindUtf8)]
    public async Task EmptyPreebPrefixedMismatchedPosteb(PemFinder finder) => await AssertPemFound(
        finder,
        "-----BEGIN -----BEGIN A-----END A-----END A-----",
        expectedLocation: 11..48,
        expectedBase64: 28..33,
        expectedLabel: 22..23);

    [Test]
    [Arguments(PemFinder.Find)]
    [Arguments(PemFinder.TryFind)]
    [Arguments(PemFinder.FindUtf8)]
    [Arguments(PemFinder.TryFindUtf8)]
    public async Task PostebEndingOverlap(PemFinder finder) => await AssertPemFound(
        finder,
        "-----BEGIN FOO-----\nSTUF HERE\n-----END -----BEGIN BAR-----\nmore stuf\n-----END BAR-----",
        expectedLocation: 39..86,
        expectedBase64: 59..68,
        expectedLabel: 50..53);

    private static async Task AssertPemFound(
        PemFinder finder, string content, Range expectedLocation, Range expectedBase64, Range expectedLabel)
    {
        (bool found, PemFields fields) = Find(finder, content);

        await Assert.That(found).IsTrue();
        await Assert.That(fields.Base64Data).IsEqualTo(expectedBase64);
        await Assert.That(fields.Location).IsEqualTo(expectedLocation);
        await Assert.That(fields.Label).IsEqualTo(expectedLabel);
    }

    private static (bool Found, PemFields Fields) Find(PemFinder finder, string content)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(content);
        PemFields fields;
        switch (finder)
        {
            case PemFinder.Find:
                return (true, PemEncoding.Find(content));
            case PemFinder.TryFind:
                return (PemEncoding.TryFind(content, out fields), fields);
            case PemFinder.FindUtf8:
                return (true, PemEncoding.FindUtf8(utf8));
            default:
                return (PemEncoding.TryFindUtf8(utf8, out fields), fields);
        }
    }
}
