// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetWasm.Splitting;

// Code splitting (docs/code-splitting.md): with NetWasmCodeSplitting the code only the "reports" and "editor"
// LoadAsync lambdas reach moves into pieces the host fetches on first use: static calls, virtual overrides and an
// interface implementation only the piece constructs, a delegate the piece creates, a generic only the piece
// instantiates, strings and statics, and exceptions that cross between the modules. The unsplit build runs the same
// code from one module; both give the same results. The browser fixture and the Node fixture
// (tests/end-to-end/code-splitting) share it.
public abstract class Widget
{
    public abstract int Area();
    public virtual string Describe() => "widget";
}

public interface IShape
{
    int Perimeter();
}

public sealed class ReportException(int code) : Exception("report " + code)
{
    public int Code { get; } = code;
}

// Constructed only in the "reports" piece.
public sealed class ReportWidget(int size) : Widget
{
    public override int Area() => size * size;
    public override string Describe() => "report " + Reports.Title;
}

public sealed class Square : IShape
{
    public int Side { get; init; }
    public int Perimeter() => Side * 4;
}

public sealed class Box<T>(T value)
{
    public T Value { get; } = value;
}

public static class Reports
{
    public static int Made;
    public static string Title = "Quarterly " + (DateTime.MinValue.Year + 2025).ToString();

    public static Widget Make(int size) { Made++; return new ReportWidget(size); }
    public static IShape Shape(int side) => new Square { Side = side };
    public static Func<int, int> Scaler(int factor) => value => value * factor + Made;
    public static int Fail(int code) => throw new ReportException(code);

    public static long Boxes(int count)
    {
        var boxes = new List<Box<long>>();
        for (var i = 1; i <= count; i++) boxes.Add(new Box<long>(i * 1000L));
        var total = 0L;
        foreach (var box in boxes) total += box.Value;
        return total;
    }

    // Catches an exception the main module throws through a callback it was given.
    public static int Guard(Func<int> call)
    {
        try { return call(); }
        catch (InvalidOperationException exception) { return exception.Message.Length; }
    }
}

public static class Editor
{
    public static Dictionary<string, int> Counts = new();

    public static int Edit(string text)
    {
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            Counts[word] = Counts.TryGetValue(word, out var count) ? count + 1 : 1;
        return Counts.Count * 100 + text.Length;
    }
}

public static class Slice
{
    // Main-module work: runs before any piece is fetched.
    public static int MainWork(int input)
    {
        var total = 0;
        for (var i = 0; i < input; i++) total += i * 3;
        return total;
    }

    public static async Task<string> OpenReports(int input)
    {
        var parts = new List<string>();
        var widget = await LazyModule.LoadAsync("reports", () => Reports.Make(input));
        parts.Add("area=" + widget.Area());
        parts.Add("describe=" + widget.Describe());
        var shape = await LazyModule.LoadAsync("reports", () => Reports.Shape(input));
        parts.Add("perimeter=" + shape.Perimeter());
        var scale = await LazyModule.LoadAsync("reports", () => Reports.Scaler(3));
        parts.Add("scaled=" + scale(input));
        try
        {
            await LazyModule.LoadAsync("reports", () => Reports.Fail(input));
            parts.Add("fail=none");
        }
        catch (ReportException exception)
        {
            parts.Add("fail=" + exception.Code + ":" + exception.Message);
        }
        parts.Add("boxes=" + await LazyModule.LoadAsync("reports", () => Reports.Boxes(input)));
        parts.Add("guard=" + await LazyModule.LoadAsync("reports",
            () => Reports.Guard(() => throw new InvalidOperationException("from main"))));
        parts.Add("made=" + Reports.Made);
        return string.Join(";", parts);
    }

    public static Task<int> OpenEditor(string text) => LazyModule.LoadAsync("editor", () => Editor.Edit(text));
}
