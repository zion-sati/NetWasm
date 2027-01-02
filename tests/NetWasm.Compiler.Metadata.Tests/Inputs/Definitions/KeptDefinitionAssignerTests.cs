// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

// The C# compiler orders an assembly's tables by its source and numbers what it generates by its members' places, so an edit
// moves and renames what it does not touch. A patched program's compile knows everything by what it was.
public sealed class KeptDefinitionAssignerTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;

        public interface IShape { int Area(); }

        public class Program : IShape
        {
            private static int s_count;
            private readonly Func<int> _made = () => 3;
            public Program() { }
            public Program(int value) => s_count = value;
            private static void Log(object value) { }
            public virtual int Area() => 1;
            public void Lambda() { Action a = () => s_count++; a(); }
            public int Closure(int value) { var y = value; Action a = () => y++; a(); int Add(int more) => more + y; return Add(2) + Twice(1); static int Twice(int v) => v * 2; }
            public int Closure(string value) { Func<int> length = null!; length = () => value.Length; Action<object> log = Log; log(value); return length(); }
            public async Task Later(int value) { await Task.Yield(); Func<Task> f = async () => { await Task.Delay(value); }; await f(); }
            public IEnumerable<int> Upto(int value) { for (var i = 0; i < value; i++) yield return i; }
            public T Pick<T>(T value) { Func<T> f = () => value; Func<int> k = () => 1; k(); return f(); }
            public object Anonymous() => new { A = 1, B = "x" };
            public int Size => 4;
            public int Kept { get; set; }
            public event Action? Changed;
            public void Raise() => Changed?.Invoke();

            public class Nested<T>
            {
                public T Get(T value) { Func<T> f = () => value; Action<object> log = Log; log(value!); return f(); }
                public async Task<T> Wait(T value) { await Task.Yield(); return value; }
            }
        }
        """;

    // Everything an added member moves: rows, the ordinals of lambdas, closures, state machines and cached delegates, and the
    // numbers of anonymous types and cached method groups.
    private const string Above = """
            private static void Warn(object value) { }
            public object Added(int value) { Func<int> f = () => value; Action<object> warn = Warn; warn(f()); return new { Z = 1 }; }
            public async Task AddedLater() { await Task.Yield(); Action a = () => Warn(1); a(); }
            private static int s_added;
            public Program(string added) { }
        """;

    private static readonly string Extended = Edited("private static int s_count;", Above + "private static int s_count;");

    [Fact]
    public void AnAddedMemberMovesNothing()
    {
        using var assembly = new EditedAssembly(Source);
        var before = assembly.Describe();

        var delta = assembly.Edit(Extended);

        var after = assembly.Describe();
        Assert.Equal(Lines(before), Lines(after.Where(definition => before.ContainsKey(definition.Key))));
        Assert.Equal(AssemblyInputChange.Extended, delta.Change);
        Assert.Equal([], delta.ChangedBodies.Select(token => after[token]));
        Assert.Subset(delta.Added.ToHashSet(), after.Keys.Except(before.Keys).ToHashSet());
        Assert.All(after.Where(definition => !before.ContainsKey(definition.Key)), definition => Assert.DoesNotContain(definition.Value, before.Values));
    }

    // A second edit finds what the first added where it was put, wherever the image has it now.
    [Fact]
    public void WhatAnEditAddedStaysToo()
    {
        using var assembly = new EditedAssembly(Source);
        assembly.Edit(Extended);
        var before = assembly.Describe();

        var delta = assembly.Edit(Edited("private static int s_count;", "public int First() { Func<int> f = () => 9; return f(); }" + Above + "private static int s_count;"));

        Assert.Equal(Lines(before), Lines(assembly.Describe().Where(definition => before.ContainsKey(definition.Key))));
        Assert.Equal((AssemblyInputChange.Extended, 0), (delta.Change, delta.ChangedBodies.Length));
        Assert.Contains(assembly.Token("::First("), delta.Added);
    }

    // The running program still has the removed method, and code of it may be running.
    [Fact]
    public void ARemovedDefinitionsTokenIsNeverAnothers()
    {
        using var assembly = new EditedAssembly(Extended);
        var before = assembly.Describe();
        var removed = assembly.Token("::AddedLater(");

        var removal = assembly.Edit(Source);
        Assert.Equal((AssemblyInputChange.BodiesChanged, 0), (removal.Change, removal.ChangedBodies.Length));
        var addition = assembly.Edit(Edited("public int Size => 4;", "public int Size => 4; public int Other() => 5;"));
        Assert.All(addition.Added, token => Assert.DoesNotContain(token, before.Keys));

        // One that comes back is what it was, with its body to compile again.
        var back = assembly.Edit(Extended);
        Assert.Equal(removed, assembly.Token("::AddedLater("));
        Assert.Contains(removed, back.ChangedBodies);
        Assert.Equal(Lines(before), Lines(assembly.Describe()));
    }

    [Theory]
    [InlineData("Area() => 1;", "Area() => 2;", "::Area(")]
    [InlineData("s_count++;", "s_count--;", "::<Lambda>b__")]
    [InlineData("more + y", "more - y", "::<Closure>g__Add|")]
    [InlineData("v * 2", "v * 3", "::<Closure>g__Twice|")]
    [InlineData("=> 1; k();", "=> 7; k();", "::<Pick>b__")]
    public void AnEditedBodyIsItsMethodsAlone(string from, string to, string method)
    {
        using var assembly = new EditedAssembly(Source);

        var delta = assembly.Edit(Edited(from, to));

        Assert.Equal(AssemblyInputChange.BodiesChanged, delta.Change);
        Assert.Contains(method, assembly.Describe()[Assert.Single(delta.ChangedBodies)], StringComparison.Ordinal);
    }

    // What objects and method tables hold, and what code that uses a type or member was compiled by.
    [Theory]
    [InlineData("private readonly Func<int> _made = () => 3;", "")]
    [InlineData("private readonly Func<int> _made = () => 3;", "private readonly Func<int, int> _made = x => 3;")]
    [InlineData("private static int s_count;", "private static int s_count; ~Program() { }")]
    // C# also writes which method a finalizer overrides, and other languages only the name.
    [InlineData("private static int s_count;", "private static int s_count; protected virtual void Finalize() { }")]
    [InlineData("private static int s_count;", "private static int s_count; static Program() { }")]
    [InlineData("private static int s_count;", "private static int s_count; [System.Runtime.CompilerServices.ModuleInitializer] internal static void Start() { }")]
    [InlineData("class Program : IShape", "abstract class Program : IShape")]
    [InlineData("private static void Log", "public static void Log")]
    // What a lookup of a member by its name finds depends on these.
    [InlineData("private static int s_count;", "public static int s_count;")]
    [InlineData("private static int s_count;", "private int s_count;")]
    [InlineData("public int Size => 4;", "internal int Size => 4;")]
    [InlineData("public int Kept { get; set; }", "public int Kept { get; private set; }")]
    [InlineData("public int Kept { get; set; }", "public int Kept { get; init; }")]
    [InlineData("public int Kept { get; set; }", "public int Kept { get; }")]
    [InlineData("public int Size => 4;", "public int Size { get => 4; set { } }")]
    [InlineData("public int Size => 4;", "[Obsolete] public int Size => 4;")]
    [InlineData("class Nested<T>", "class Nested<T> where T : notnull, new()")]
    [InlineData("int Area(); }", "int Area(); int Perimeter() => 0; }")]
    public void AChangedDefinitionChangesTheShape(string from, string to)
    {
        using var assembly = new EditedAssembly(Source);

        var delta = assembly.Edit(Edited(from, to));

        Assert.Equal((AssemblyInputChange.ShapeChanged, 0, 0), (delta.Change, delta.ChangedBodies.Length, delta.Added.Length));
    }

    // An object of a class has no table of methods, so this is an edit of members (ChangedVirtualMethodReader). The callers of a struct's
    // methods know which one answers.
    [Theory]
    [InlineData("class", AssemblyInputChange.Extended)]
    [InlineData("struct", AssemblyInputChange.ShapeChanged)]
    public void AVirtualMethodIsAMemberOfAClassAndTheShapeOfAStruct(string kind, AssemblyInputChange change)
    {
        string plain = $"public {kind} Part {{ public int A; }}", given = $"public {kind} Part {{ public int A; public override string ToString() => \"\"; }}";
        using var assembly = new EditedAssembly(plain);

        var added = assembly.Edit(given);
        Assert.Equal(change, added.Change);
        Assert.Equal(change == AssemblyInputChange.Extended ? [assembly.Token("::ToString(")] : [], added.Added);

        var removed = assembly.Edit(plain);
        Assert.Equal(change == AssemblyInputChange.Extended ? [true] : [], removed.Removed.Select(static method => method.IsVirtual));
    }

    // A closure that holds something else is to a running program another type of another name, with its members. The method it is
    // made of changed, and nothing else. What holds what the first did is the first type again.
    [Theory]
    [InlineData("() => y++;", "() => y += value;")]
    [InlineData("() => value.Length;", "() => value.Length + length!.GetHashCode();")]
    [InlineData("Action a = () => y++; a(); int Add", "y++; int Add")]
    public void AClosureThatHoldsSomethingElseIsAnotherType(string from, string to)
    {
        using var assembly = new EditedAssembly(Source);
        var before = assembly.Describe();

        var delta = assembly.Edit(Edited(from, to));

        var after = assembly.Describe();
        Assert.Equal(AssemblyInputChange.Extended, delta.Change);
        Assert.All(delta.Added, token => Assert.DoesNotContain(after[token], before.Values));
        Assert.Contains(delta.ChangedBodies, token => after[token].Contains("::Closure(", StringComparison.Ordinal));
        assembly.Edit(Source);
        Assert.Equal(Lines(before), Lines(assembly.Describe()));
    }

    // What existing code neither holds nor was compiled by.
    [Theory]
    [InlineData("public int Size => 4;", "public int Size => 4; public int Other => 5;", 2)]
    [InlineData("public int Size => 4;", "public int Size => 4; private static int s_other;", 1)]
    [InlineData("public int Size => 4;", "public int Size => 4; private static int s_other = 5;", 2)]
    [InlineData("public int Size => 4;", "public int Size => 4; public class Other { }", 2)]
    [InlineData("public int Size => 4;", "public int Size => 4; public int Other<U>(U value) => 5;", 1)]
    public void AnAddedDefinitionChangesNoOther(string from, string to, int added)
    {
        using var assembly = new EditedAssembly(Source);

        var delta = assembly.Edit(Edited(from, to));

        Assert.Equal((AssemblyInputChange.Extended, 0, added), (delta.Change, delta.ChangedBodies.Length, delta.Added.Length));
    }

    // The C# compiler puts one annotation on the type once most of its members would have the same, so a second method takes the
    // first one's away.
    [Theory]
    [InlineData("", "public string Other() => \"b\";", AssemblyInputChange.Extended, new[] { 0x02000002, 0x06000001 })]
    [InlineData("public string? Other() => null;", "public string Other() => \"b\";", AssemblyInputChange.BodiesChanged, new[] { 0x02000002, 0x06000001, 0x06000002 })]
    public void AnnotationsMoveWithoutAChangeOfShape(string before, string after, AssemblyInputChange change, int[] moved)
    {
        static string Annotated(string member) => $"#nullable enable\npublic class Program {{ public string Text() => \"a\"; {member} }}";
        using var assembly = new EditedAssembly(Annotated(before));

        var delta = assembly.Edit(Annotated(after));

        Assert.Equal(change, delta.Change);
        Assert.Equal(moved, delta.Reannotated);
    }

    // The C# compiler knows a generic attribute by a constructed type, which has no name of its own.
    [Fact]
    public void AGenericAttributeIsShape()
    {
        static string Marked(string argument) =>
            $"public class MarkerAttribute<T> : System.Attribute {{ }} public class Program {{ [Marker<{argument}>] public int Size => 4; }}";
        using var assembly = new EditedAssembly(Marked("int"));

        Assert.Equal(AssemblyInputChange.ShapeChanged, assembly.Edit(Marked("long")).Change);
    }

    [Fact]
    public void AMovedDefinitionsAssemblyHasOtherTokensThanItsImage()
    {
        using var assembly = new EditedAssembly(Source);

        assembly.Edit(Extended);

        Assert.False(Snapshot(assembly.Current).HasImageDefinitions);
    }

    // Without the assembly's definitions from the last compile, its image's own tokens are its tokens.
    [Fact]
    public void AnAssemblyWithoutKeptDefinitionsHasItsImagesTokens()
    {
        using var assembly = new EditedAssembly(Source);

        Assert.True(assembly.Current.Tokens.AreImages);
        Assert.Same(DefinitionNames.Image, assembly.Current.Names);
        Assert.True(Snapshot(assembly.Current).HasImageDefinitions);
        Assert.NotEmpty(assembly.Inputs.Find("Fixture")!.Detail!.Definitions);
    }

    [Fact]
    public void ItsCollaboratorsAreRequired()
    {
        var renamer = new DefinitionRenamer(new GeneratedNameChooser(new GeneratedNameOrdinalRewriter(), new DefinitionNameReader()),
            new DefinitionNameReader(), new GenericDefinitionReader());
        var owners = ImageDefinitionReaderFactory.CreateOwners();
        var fields = new BesideObjectFieldClassifier(new ValueTypeBaseChecker());
        Assert.Throws<ArgumentNullException>("last", () => new KeptDefinitionAssigner(null!, owners, ImageDefinitionReaderFactory.Create(), renamer, fields));
        Assert.Throws<ArgumentNullException>("owners", () => new KeptDefinitionAssigner(CompilationInputs.Empty, null!, ImageDefinitionReaderFactory.Create(), renamer, fields));
        Assert.Throws<ArgumentNullException>("definitions", () => new KeptDefinitionAssigner(CompilationInputs.Empty, owners, null!, renamer, fields));
        Assert.Throws<ArgumentNullException>("renamer", () => new KeptDefinitionAssigner(CompilationInputs.Empty, owners, ImageDefinitionReaderFactory.Create(), null!, fields));
        Assert.Throws<ArgumentNullException>("besideObjects", () => new KeptDefinitionAssigner(CompilationInputs.Empty, owners, ImageDefinitionReaderFactory.Create(), renamer, null!));
    }

    private static MetadataCompilationSnapshot Snapshot(ManagedAssembly assembly) => new([assembly], assembly.Identity, [], [], []);

    private static string Edited(string from, string to)
    {
        Assert.Contains(from, Source, StringComparison.Ordinal);
        return Source.Replace(from, to, StringComparison.Ordinal);
    }

    private static IEnumerable<string> Lines(IEnumerable<KeyValuePair<int, string>> definitions) =>
        definitions.OrderBy(definition => definition.Key).Select(definition => $"{definition.Key:x8} {definition.Value}");
}
