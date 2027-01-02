// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Tests.Rewriting;

/// <summary>A program with one method for each kind of code, and edits inside them.</summary>
internal static class RewriterSource
{
    public const string Program = """
        using System; using System.Collections.Generic; using System.Linq; using System.Runtime.CompilerServices; using System.Runtime.InteropServices; using System.Threading.Tasks;
        [assembly: System.Reflection.AssemblyTitle("title")]
        public static class CFirst { public static int Shortened() { var one = 1; return one; } }
        namespace Avalonia.Markup.Xaml { public static class AvaloniaXamlLoader { public static void Load(object target) { } } }
        public interface IShape { int Size { get; } }
        public interface IEmpty { }
        [AttributeUsage(AttributeTargets.All)] public sealed class AddedAttribute : Attribute { }
        public class CBase<T> { public virtual string Say(T value) => "base" + value; public class Inner<U> { public T First; public U Second; public V Take<V>(T a, U b, V c) => c; } }
        [Obsolete("old")] public sealed class CMain : CBase<int>, IShape
        {
            public const int Limit = 5;
            private int _count = 1;
            public static readonly string Name = "name";
            public event Action Changed;
            int IShape.Size => 3;
            public string Title { get; set; } = "title";
            public CMain() { _count = 2; }
            static CMain() { }
            public override string Say(int value) => base.Say(value) + "one";
            public int Number() => 41;
            public string Text() => "text";
            public Func<int, int> Lambda(int by) => value => value * by + 10;
            public int Local(int value) { int Twice(int x) => x * 2; return Twice(value) + 20; }
            public IEnumerable<int> Iterate() { for (var i = 0; i < 3; i++) yield return i * 30; }
            public async Task<int> Wait(Task<int> other) { var value = await other; return value + 40; }
            public T Generic<T, U>(T value, List<U> list) where T : class where U : struct { var inner = new CBase<T>.Inner<U>(); inner.First = value; Dictionary<U, T[]> map = new(); map[list[0]] = new[] { inner.Take(value, list[0], value) }; return map.Values.First()[0] ?? default(T); }
            public int Switch(int value) { switch (value) { case 0: return 50; case 1: return 51; case 2: return 52; case 3: return 53; case 4: return 54; default: return 55; } }
            public int Handlers(string text) { try { return int.Parse(text) + 60; } catch (FormatException) when (text.Length > 1) { return 61; } catch (Exception e) { return e.Message.Length; } finally { _count++; } }
            public unsafe int Pointers(int[] values) { fixed (int* first = values) { var span = stackalloc int[2]; span[0] = 70; return *first + span[0]; } }
            public int Rectangle() { var grid = new int[2, 3]; grid[1, 2] = 80; ref var one = ref grid[1, 2]; one++; return grid[1, 2]; }
            public double Numbers() => 90.5 + 3000000000L + 1.5f;
            public Type Token() => typeof(Dictionary<,>);
            public string Records() => (new CPoint(1, 2) with { X = 100 }).ToString();
            public void Raise() { Changed?.Invoke(); Title += Limit + Name; }
            public int Line([CallerLineNumber] int line = 0) => line;
            public int CallsLine() => Line();
            public void Load() { _count = 110; }
            public void Empty() { }
            private static int Removed() => 120;
            public void Cleared() { _count = 130; }
            public static int Zero() => 140;
            public static int First, Second, Third;
            public int Assign() { (First, Second) = (170, 171); Third = 172; return First + Second + Third; }
            public int Many(int a, int b, int c, int d, int e) { e += a + b + c + d; Add(ref e); return e; }
            private static void Add(ref int value) => value += 150;
            public unsafe int Pointer() => 160;
            [DllImport("none", EntryPoint = "entry")] private static extern int Imported(int value);
        }
        public record CPoint(int X, int Y);
        public partial class CPart { public int One() => 1; }
        """;

    // Each changes only code: what is replaced, and what it is replaced with.
    public static TheoryData<string, string> CodeEdits => new()
    {
        { "=> 41;", "=> 42;" },
        { "=> \"text\";", "=> \"another text\" + _count + Title;" },
        { "x * 2;", "x * 3 + 1;" },
        { "yield return i * 30;", "{ yield return i; yield return i * 31; }" },
        { "return value + 40;", "{ Console.WriteLine(value); return value + 41; }" },
        { "?? default(T)", "?? inner.Take(value, list[1], value)" },
        { "return 52;", "return Text().Length;" },
        { "return 61;", "{ throw new InvalidOperationException(text, null); }" },
        { "span[0] = 70;", "span[1] = 71; span[0] = span[1];" },
        { "grid[1, 2] = 80;", "grid[1, 2] = 81; grid[0, 0] = grid.GetLength(0);" },
        { "90.5 + 3000000000L + 1.5f", "91.25 - 4000000000L * 2.5f" },
        { "typeof(Dictionary<,>)", "typeof(CBase<>.Inner<>)" },
        // A reference that nobody may write to is marked in the signature.
        { "=> \"text\";", "=> \"text\".AsSpan()[1].ToString();" },
        { "e += a + b + c + d; Add(ref e);", "a = e * 2; d -= a; Add(ref d); Add(ref e); e += d;" },
        { "with { X = 100 }", "with { X = 101, Y = Limit }" },
        { "Changed?.Invoke();", "Changed += Empty; Changed?.Invoke(); Changed = null;" },
        { "_count = 2; }", "_count = 3; Title = nameof(CMain); }" },
        { "static CMain() { }", "static CMain() { Console.Write(Limit); }" },
        { "public void Empty() { }", "public void Empty() { System.Text.StringBuilder text = new(); text.Append('x').Append(1).AppendLine(); System.Threading.Volatile.Read(ref _count); }" },
        // Only lines move, and the number that a caller gives.
        { "public int Number()", "\n\npublic int Number()" },
        { "public void Load()", "\npublic void Load()" },
        { "public void Cleared()", "\npublic void Cleared()" },
        { "namespace Avalonia", "// a comment\nnamespace Avalonia" },
        { "=> 41;", "=> 41; // a comment" },
    };

    // Each changes a definition.
    public static TheoryData<string, string> DefinitionEdits => new()
    {
        { "(\"title\")]", "(\"other\")]" },
        { "[assembly:", "[module: Added] [assembly:" },
        { "Obsolete(\"old\")", "Obsolete(\"older\")" },
        { "public sealed class CMain", "public class CMain" },
        { "CBase<int>, IShape", "CBase<int>, IShape, IEmpty" },
        { "Limit = 5", "Limit = 6" },
        { "EntryPoint = \"entry\"", "EntryPoint = \"other\"" },
        { "public unsafe int Pointer() => 160;", "public unsafe int Pointer() => 160; private unsafe delegate*<int, int> _pointer;" },
        { "private int _count", "internal int _count" },
        { "int _count = 1", "long _count = 1" },
        { "static readonly string Name", "static string Name" },
        { "public event Action", "internal event Action" },
        { "public event Action", "[Added] public event Action" },
        { "Title { get; set; }", "Title { get; private set; }" },
        { "public int Number()", "public long Number()" },
        { "public int Number()", "internal int Number()" },
        { "public int Number()", "[MethodImpl(MethodImplOptions.NoInlining)] public int Number()" },
        { "public int Number()", "[Obsolete] public int Number()" },
        { "public int Number()", "public int Added() => 1; public int Number()" },
        { "public int Number() => 41;", "" },
        { "Switch(int value) { switch (value)", "Switch(int input) { switch (input)" },
        { "Switch(int value)", "Switch(int value = 1)" },
        { "Switch(int value)", "Switch([Optional] int value)" },
        { "where T : class", "where T : class, new()" },
        { "where U : struct", "where U : struct, IComparable" },
        { "Generic<T, U>(T value", "Generic<[Added] T, U>(T value" },
        { "record CPoint(int X, int Y)", "record CPoint(int X, long Y)" },
        { "\"text\";", "\"text\" + new { A = 1 };" },
        { "=> \"text\";", "=> ((Func<string>)(() => \"text\"))();" },
        // What the compiler makes for a lambda gets one more field.
        { "value * by + 10", "value - by * _count" },
        { "base.Say(value) + \"one\"", "string.Join(\",\", new HashSet<(int, string)> { (value, base.Say(value)) }.Select(x => x.Item2).ToArray().Length)" },
    };
}
