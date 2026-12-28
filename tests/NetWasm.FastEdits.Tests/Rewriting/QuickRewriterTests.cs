// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Tests.Rewriting;

/// <summary>Without running the step again, the quick way gives what the step gives, or refuses.</summary>
public sealed class QuickRewriterTests : IDisposable
{
    private static readonly AssemblyOutliner Outliner = new();
    private static readonly QuickRewriter Rewriter = new(Outliner, new MethodReplacer());

    private static readonly int[] Values = [3];

    private readonly TestFolder _folder = new();

    public static TheoryData<string, string> CodeEdits => RewriterSource.CodeEdits;

    public static TheoryData<string, string> DefinitionEdits => RewriterSource.DefinitionEdits;

    public void Dispose() => _folder.Dispose();

    private EmittedAssembly Emit(string source)
    {
        _folder.Write("a.cs", source);
        var emitted = TestFolder.Emit(new GeneratorRunner().Run(_folder.Load(_folder.Arguments("/unsafe+", "/nowarn:CS0067", "a.cs"))));
        Assert.True(emitted.Assembly.Length > 0, string.Join('\n', emitted.Diagnostics));
        return emitted;
    }

    private RewrittenAssembly First()
    {
        var source = Emit(RewriterSource.Program);
        return new RewrittenAssemblyReader(Outliner).Read(source, TestStep.Run(source));
    }

    private static string Edit(string old, string now)
    {
        Assert.Contains(old, RewriterSource.Program, StringComparison.Ordinal);
        return RewriterSource.Program.Replace(old, now, StringComparison.Ordinal);
    }

    private static void AssertSame(EmittedAssembly expected, EmittedAssembly actual)
    {
        var (one, other) = (Outliner.Outline(expected.Assembly, expected.Symbols), Outliner.Outline(actual.Assembly, actual.Symbols));
        Assert.Equal(one.Definitions, other.Definitions);
        Assert.Equal(one.Methods.Count, other.Methods.Count);
        Assert.All(one.Methods, method =>
        {
            Assert.Equal(method.Value.Body, other.Methods[method.Key].Body);
            Assert.Equal(method.Value.Lines, other.Methods[method.Key].Lines);
        });
        Assert.Equal(Run(expected), Run(actual));
    }

    // What the program does, whatever the outlines say of it.
    private static string[] Run(EmittedAssembly emitted)
    {
        var context = new AssemblyLoadContext("one run", isCollectible: true);
        try
        {
            var type = context.LoadFromStream(new MemoryStream([.. emitted.Assembly]), new MemoryStream([.. emitted.Symbols])).GetType("CMain", throwOnError: true)!;
            var main = Activator.CreateInstance(type);
            object?[] results =
            [
                Call("Number"), Call("Text"), ((Func<int, int>)Call("Lambda", 7)!)(5), Call("Local", 5), string.Join(',', (IEnumerable<int>)Call("Iterate")!),
                ((Task<int>)Call("Wait", Task.FromResult(2))!).GetAwaiter().GetResult(), Call("Say", 9), .. Enumerable.Range(0, 6).Select(value => Call("Switch", value)),
                Call("Handlers", "5"), Call("Handlers", "xyz"), Call("Handlers", "x"), Call("Pointers", Values), Call("Rectangle"), Call("Numbers"), Call("Token"),
                Call("Records"), Call("Raise"), Call("CallsLine"), Call("Load"), Call("Empty"), Call("Cleared"), Call("Many", 1, 2, 3, 4, 5), Call("Pointer"), Call("Assign"), type.GetProperty("Title")!.GetValue(main),
                type.GetMethod("Generic")!.MakeGenericMethod(typeof(string), typeof(int)).Invoke(main, ["g", new List<int> { 1, 2 }]),
            ];
            return [.. results.Select(static result => result?.ToString() ?? "nothing")];

            object? Call(string name, params object?[] arguments)
            {
                try
                {
                    return type.GetMethod(name)!.Invoke(main, arguments);
                }
                catch (TargetInvocationException thrown)
                {
                    return thrown.InnerException!.ToString();
                }
            }
        }
        finally
        {
            context.Unload();
        }
    }

    [Theory]
    [MemberData(nameof(CodeEdits))]
    public void GivesWhatTheStepGives(string old, string now)
    {
        var last = First();
        var source = Emit(Edit(old, now));

        AssertSame(TestStep.Run(source), Rewriter.Rewrite(last, source));
    }

    [Theory]
    [MemberData(nameof(DefinitionEdits))]
    public void RefusesAnotherDefinition(string old, string now)
    {
        var last = First();
        var source = Emit(Edit(old, now));

        Assert.Equal("A definition changed, not only the code in methods.", Assert.Throws<BuildNeededException>(() => Rewriter.Rewrite(last, source)).Message);
    }

    // The step gives a method another body, or would now, or takes it away.
    [Theory]
    [InlineData("_count = 110;", "_count = 111;", "A later step of the build rewrites CMain::Load")]
    [InlineData("=> 120;", "=> 121;", "A later step of the build rewrites CMain::Removed")]
    [InlineData("public static class CFirst", "\npublic static class CFirst", "a later step of the build rewrites it.")]
    // No later step has anything to do with these.
    [InlineData("public int Number() => 41;", "\n#line 1 \"other.cs\"\npublic int Number() => 41;", "is in another file.")]
    // The same instructions, and as many statements.
    [InlineData("(First, Second) = (170, 171); Third = 172;", "First = 170; (Second, Third) = (171, 172);", "begin elsewhere in its code.")]
    [InlineData("=> 160;", "=> ((delegate*<int>)&Zero)();", "calls a function pointer.")]
    [InlineData("=> 160;", "{ delegate*<int> zero = &Zero; return zero(); }", "A method uses ")]
    [InlineData("public void Empty() { }", "public void Empty() { Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this); }", "loads XAML.")]
    public void RefusesWhatItCannotDo(string old, string now, string reason)
    {
        var last = First();
        var source = Emit(Edit(old, now));

        Assert.Contains(reason, Assert.Throws<BuildNeededException>(() => Rewriter.Rewrite(last, source)).Message, StringComparison.Ordinal);
    }

    // Such a program may use a core library that Mono.Cecil does not know, and it would add a reference to one that it does.
    [Theory]
    [InlineData("=> 41;", "=> 42;")]
    [InlineData("=> 160;", "=> ((delegate*<int>)&Zero)();")]
    [InlineData("public int Number()", "\npublic int Number()")]
    public void KeepsWhatTheCompilerWritesWhereNoStepChangesIt(string old, string now)
    {
        var first = Emit(RewriterSource.Program);
        var last = new RewrittenAssemblyReader(Outliner).Read(first, first);
        var source = Emit(Edit(old, now));

        Assert.Same(source, Rewriter.Rewrite(last, source));
    }

    // Symbols alone make it another file, and such a step may do more to the next one.
    [Fact]
    public void AStepThatChangesOnlyTheSymbolsIsAStep()
    {
        var first = Emit(RewriterSource.Program);
        var other = Emit(Edit("public int Number()", "\npublic int Number()"));

        Assert.True(new RewrittenAssemblyReader(Outliner).Read(first, first).IsUnchanged);
        Assert.False(new RewrittenAssemblyReader(Outliner).Read(first, first with { Symbols = other.Symbols }).IsUnchanged);
        Assert.False(new RewrittenAssemblyReader(Outliner).Read(first, TestStep.Run(first)).IsUnchanged);
    }

    [Theory]
    [InlineData("=> 41;", "=> 42;")]
    [InlineData("public int Number()", "\npublic int Number()")]
    public void HasTheIdThatTheStepGives(string old, string now)
    {
        var last = First();
        var source = Emit(Edit(old, now));

        var id = Id(Rewriter.Rewrite(last, source));

        Assert.Equal(Id(TestStep.Run(source)), id);
        Assert.NotEqual(Id(last.Result), id);
    }

    private static Guid Id(EmittedAssembly emitted)
    {
        using var file = new PEReader(emitted.Assembly);
        var reader = file.GetMetadataReader();
        return reader.GetGuid(reader.GetModuleDefinition().Mvid);
    }

    [Fact]
    public void EachEditStartsFromTheStepsOwnOutput()
    {
        var last = First();
        var one = Emit(Edit("=> 41;", "=> 42;"));
        Rewriter.Rewrite(last, one);
        var other = Emit(Edit("=> \"text\";", "=> \"other\";"));

        AssertSame(TestStep.Run(other), Rewriter.Rewrite(last, other));
        Assert.Same(last.Result, Rewriter.Rewrite(last, Emit(RewriterSource.Program)));
    }
}
