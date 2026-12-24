// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats.FormatFixtures;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats;

public sealed class CompositeFormatTextSelectorTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Id = ImportFixtures.Named("Fixtures", "Id", isValueType: true);
    private static readonly CliTypeIdentity Plain = ImportFixtures.Named("Fixtures", "Plain");
    private static readonly CliTypeIdentity Str =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly CompositeFormatTextSelector _selector = new();

    private CliTypeIdentity[]? Select(CompositeFormatCall call, string format,
        (CliTypeIdentity Type, bool Boxed)[] arguments, uint item = 0)
    {
        Assert.True(CompositeFormatParser.TryParse(format, out _, out _, out _, out var encoded));
        return _selector.Select(call, new(0, encoded!, item, 0), new(
            [.. arguments.Select(argument => argument.Type)], [],
            [.. arguments.Select((argument, index) => argument.Boxed ? index : (int?)null)]));
    }

    [Fact]
    public void KeysAreJoinedAsStrings()
    {
        var texts = Select(new(3, false, Keys: true), "{0}{1}{2}", [(Int, true), (Id, true), (Plain, false)])!;

        Assert.Equal(["primitive:string", AnyReference.CanonicalName, Plain.CanonicalName], texts.Select(type => type.CanonicalName));
    }

    [Fact]
    public void IntegersStringsAndOnceNamedClassesAreWrittenAsText()
    {
        var texts = Select(new(3, false), "{0}{1}{1}{2}", [(Int, true), (Str, false), (Plain, false)])!;

        Assert.Equal(["primitive:string", "primitive:string", Plain.CanonicalName], texts.Select(type => type.CanonicalName));
    }

    [Fact]
    public void AnythingElseKeepsTheTypedForm()
    {
        Assert.Null(Select(new(1, false, Builder: true), "{0}", [(Str, false)]));
        Assert.Null(Select(new(1, true), "{0}", [(Str, false)]));
        Assert.Null(Select(new(1, false), "{0}", [(Str, false)], item: 1));
        Assert.Null(Select(new(1, false), "{0,4}", [(Str, false)]));
        Assert.Null(Select(new(4, false), "{0}{1}{2}{3}", [(Str, false), (Str, false), (Str, false), (Str, false)]));
        Assert.Null(Select(new(1, false), "{0}", [(Id, true)]));
        Assert.Null(Select(new(1, false), "{0}", [(Id, false)]));
        Assert.Null(Select(new(1, false), "{0}", [(AnyReference, false)]));
        Assert.Null(Select(new(1, false), "{0}{0}", [(Plain, false)]));
    }
}
