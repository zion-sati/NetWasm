// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Inputs;

// The inputs of an assembly the C# compiler made: an edit to a body changes that body's fingerprint and nothing else's, and
// an edit to a definition changes the shape.
public sealed class CompiledAssemblyInputsTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        public interface IShape { int Area(); }
        public class Shape<T> : IShape where T : class
        {
            private const int Limit = 3;
            private static readonly int[] Sides = [1, 2, 3, 4, 5];
            public T? Tag;
            int IShape.Area() => Limit;
            public event Action? Changed;
            public int Size { get; set; }
            public int Read(string text, int at = 7)
            {
                try { return int.Parse(text) + Sides[at]; }
                catch (FormatException) when (at > 1) { return 1; }
                finally { Changed?.Invoke(); }
            }
            public static async Task<int> Later() { await Task.Yield(); return 41; }
            public static async IAsyncEnumerable<int> Many() { await Task.Yield(); yield return 51; }
            public static int Plain() => 61;
        }
        """;

    [Fact]
    public void TheSameSourceHasTheSameInputs()
    {
        var first = Read(Source);
        var second = Read(Source);

        Assert.Equal(first.Shape, second.Shape);
        Assert.Equal(first.Bodies.OrderBy(body => body.Key), second.Bodies.OrderBy(body => body.Key));
    }

    // An async method's code is in its state machine's MoveNext, and the method compiles from it. An async iterator's method
    // only makes the machine, whose MoveNextAsync compiles from its MoveNext.
    [Theory]
    [InlineData("=> 61", "=> 62", "Plain")]
    [InlineData("return 41", "return 42", "Later")]
    [InlineData("yield return 51", "yield return 52", "System.Collections.Generic.IAsyncEnumerator<System.Int32>.MoveNextAsync")]
    [InlineData("return 1;", "return 2;", "Read")]
    [InlineData("catch (FormatException)", "catch (OverflowException)", "Read")]
    public void AnEditedBodyChangesItsMethodAndNotTheShape(string from, string to, string method)
    {
        var before = Read(Source);
        var after = Read(Source.Replace(from, to, StringComparison.Ordinal));

        Assert.Equal(before.Shape, after.Shape);
        using var compiled = CompiledAssembly.Of(Source);
        var token = MetadataTokens.GetToken(compiled.Method(method));
        var plain = MetadataTokens.GetToken(compiled.Method("get_Size"));
        Assert.NotEqual(before.Bodies[token], after.Bodies[token]);
        Assert.Equal(before.Bodies[plain], after.Bodies[plain]);
    }

    [Theory]
    [InlineData("Shape<T> : IShape where T : class", "Shape<T> : IShape, IDisposable where T : class", "int Size", "void IDisposable.Dispose() { } public int Size")]
    [InlineData("T? Tag", "T? Name", "", "")]
    [InlineData("Limit = 3", "Limit = 4", "", "")]
    [InlineData("where T : class", "where T : Attribute", "", "")]
    [InlineData("int at = 7", "int at = 8", "", "")]
    [InlineData("4, 5]", "4, 6]", "", "")]
    [InlineData("int Size", "long Size", "", "")]
    [InlineData("Action? Changed", "Action? Moved", "Changed?", "Moved?")]
    public void AnEditedDefinitionChangesTheShape(string from, string to, string alsoFrom, string alsoTo)
    {
        var edited = Source.Replace(from, to, StringComparison.Ordinal);
        if (alsoFrom.Length > 0)
            edited = edited.Replace(alsoFrom == "int Size" ? "public int Size" : alsoFrom, alsoTo, StringComparison.Ordinal);

        Assert.NotEqual(Read(Source).Shape, Read(edited).Shape);
    }

    [Fact]
    public void ABodyIsWrittenOnlyWithEverythingItNeeds()
    {
        using var compiled = CompiledAssembly.Of(Source);
        var signatures = new SignatureContentWriter();
        var writer = new MethodBodyContentWriter(signatures, new IlContentWriter());
        var content = new System.Buffers.ArrayBufferWriter<byte>();
        var entities = new EntityFingerprinterFactory(signatures).Create(compiled.Reader, new TokenDefinitionNamer(DefinitionTokens.Image), DefinitionNames.Image);
        var body = compiled.Image.GetMethodBody(compiled.Reader.GetMethodDefinition(compiled.Method("Plain")).RelativeVirtualAddress);

        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, compiled.Reader, body, entities));
        Assert.Throws<ArgumentNullException>(() => writer.Write(content, null!, body, entities));
        Assert.Throws<ArgumentNullException>(() => writer.Write(content, compiled.Reader, null!, entities));
        Assert.Throws<ArgumentNullException>(() => writer.Write(content, compiled.Reader, body, null!));
        Assert.Equal(0, content.WrittenCount);
    }

    private static AssemblyInputDetail Read(string source)
    {
        using var compiled = CompiledAssembly.Of(source);
        var assembly = compiled.Parse();
        var snapshot = new MetadataCompilationSnapshot([assembly], assembly.Identity, [], [], []);
        return CompilationInputReaderFactory.Create().Read(snapshot, CompilationInputs.Empty, ImmutableHashSet<string>.Empty).Assemblies.Single().Detail!;
    }
}
