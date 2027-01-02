// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Units;

public sealed class UnitDeclarationCodecTests
{
    internal const string Source = """
        using System.Collections.Generic;
        public abstract class Shelf<T> { public abstract T Put<U>(IReadOnlyDictionary<string, U[]> items, ref T first); }
        """;

    // Of an instantiation, for the type's arguments and its own.
    internal static UnitDeclaration Declaration(LoadedFields program)
    {
        var method = program.Metadata.Methods.Single(static method => method.Key.Assembly.Name == "App" && method.Name == "Put");
        var shelf = CliTypeIdentity.FromDefinition(program.Metadata.Types.Single(static type => type.Key.Assembly.Name == "App" && type.Name == "Shelf`1"));
        var number = CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4);
        return UnitDeclarationCodec.Of(new(method, CliTypeIdentity.GenericInstantiation(shelf, [number]), [CliTypeIdentity.SzArray(number)], method.Signature));
    }

    // Written twice into one text, the second is the numbers of types that are there.
    [Fact]
    public void ADeclarationReadsBackAsItWas()
    {
        using var program = new LoadedFields(Source);
        var declaration = Declaration(program);
        var writer = UnitModelWriter.Rent();
        UnitDeclarationCodec.Write(writer, declaration);
        var once = writer.ToArray().Length;
        UnitDeclarationCodec.Write(writer, declaration);
        var written = writer.ToArray();
        UnitModelWriter.Return(writer);

        Assert.True(written.Length < once * 3 / 2, $"{once} bytes, then {written.Length}");
        var reader = new UnitModelReader(written, new NoMethods(), new NoFields());
        AssertSame(declaration, UnitDeclarationCodec.Read(reader));
        AssertSame(declaration, UnitDeclarationCodec.Read(reader));
        Assert.True(reader.AtEnd);
    }

    [Fact]
    public void AnInstantiationBeginsWithItsDeclaration()
    {
        using var program = new LoadedFields(Source);
        var declaration = Declaration(program);
        var method = new MethodInstanceModel(program.Metadata.Methods.Single(method => method.Key == declaration.Definition), declaration.DeclaringType, declaration.MethodArguments, declaration.Signature);

        AssertSame(declaration, UnitDeclarationCodec.Read(new(UnitMethodInstanceCodec.Encode(method).Encoding, new NoMethods(), new NoFields())));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);

        Assert.Throws<ArgumentNullException>("method", () => UnitDeclarationCodec.Of(null!));
        Assert.Throws<ArgumentNullException>("writer", () => UnitDeclarationCodec.Write(null!, Declaration(program)));
        Assert.Throws<ArgumentNullException>("declaration", () => UnitDeclarationCodec.Write(new UnitModelWriter(), null!));
        Assert.Throws<ArgumentNullException>("reader", () => UnitDeclarationCodec.Read(null!));
    }

    internal static void AssertSame(UnitDeclaration expected, UnitDeclaration? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal((expected.Definition, expected.DeclaringType), (actual.Definition, actual.DeclaringType));
        Assert.Equal(expected.MethodArguments.AsEnumerable(), actual.MethodArguments);
        Assert.Equal(expected.Signature.ReturnSignatureType, actual.Signature.ReturnSignatureType);
        Assert.Equal(expected.Signature.ParameterSignatureTypes.AsEnumerable(), actual.Signature.ParameterSignatureTypes);
    }
}
