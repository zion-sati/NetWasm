// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

// Each export gives its argument to a function that returns it, so a value crosses four times: into C#, out to the
// import, back as its result and out of the export. The second export of a type waits for the import.
public static class Values
{
    [JSImport("same", "behavior.host")] private static extern bool? Same(bool? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<bool?> SameLater(bool? value);
    [JSImport("same", "behavior.host")] private static extern int? Same(int? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<int?> SameLater(int? value);
    [JSImport("same", "behavior.host")] private static extern long? Same(long? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<long?> SameLater(long? value);
    [JSImport("same", "behavior.host")] private static extern double? Same(double? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<double?> SameLater(double? value);
    [JSImport("same", "behavior.host")] private static extern DateTime Same(DateTime value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<DateTime> SameLater(DateTime value);
    [JSImport("same", "behavior.host")] private static extern DateTime? Same(DateTime? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<DateTime?> SameLater(DateTime? value);
    [JSImport("same", "behavior.host")] private static extern byte[]? Same(byte[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<byte[]?> SameLater(byte[]? value);
    [JSImport("same", "behavior.host")] private static extern sbyte[]? Same(sbyte[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<sbyte[]?> SameLater(sbyte[]? value);
    [JSImport("same", "behavior.host")] private static extern short[]? Same(short[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<short[]?> SameLater(short[]? value);
    [JSImport("same", "behavior.host")] private static extern ushort[]? Same(ushort[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<ushort[]?> SameLater(ushort[]? value);
    [JSImport("same", "behavior.host")] private static extern int[]? Same(int[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<int[]?> SameLater(int[]? value);
    [JSImport("same", "behavior.host")] private static extern uint[]? Same(uint[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<uint[]?> SameLater(uint[]? value);
    [JSImport("same", "behavior.host")] private static extern long[]? Same(long[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<long[]?> SameLater(long[]? value);
    [JSImport("same", "behavior.host")] private static extern ulong[]? Same(ulong[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<ulong[]?> SameLater(ulong[]? value);
    [JSImport("same", "behavior.host")] private static extern float[]? Same(float[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<float[]?> SameLater(float[]? value);
    [JSImport("same", "behavior.host")] private static extern double[]? Same(double[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<double[]?> SameLater(double[]? value);
    [JSImport("same", "behavior.host")] private static extern string?[]? Same(string?[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<string?[]?> SameLater(string?[]? value);
    [JSImport("same", "behavior.host")] private static extern JSObject?[]? Same(JSObject?[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<JSObject?[]?> SameLater(JSObject?[]? value);
    [JSImport("same", "behavior.host")] private static extern object?[]? Same(object?[]? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<object?[]?> SameLater(object?[]? value);
    [JSImport("same", "behavior.host")] private static extern object? Same(object? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<object?> SameLater(object? value);
    [JSImport("same", "behavior.host")] private static extern Exception? Same(Exception? value);
    [JSImport("sameLater", "behavior.host")] private static extern Task<Exception?> SameLater(Exception? value);

    [JSExport("bool")] public static bool? Bool(bool? value) => Same(value);
    [JSExport("boolLater")] public static async Task<bool?> BoolLater(bool? value) => await SameLater(value);

    [JSExport("int")] public static int? Int(int? value) => Same(value);
    [JSExport("intLater")] public static async Task<int?> IntLater(int? value) => await SameLater(value);

    [JSExport("long")] public static long? Long(long? value) => Same(value);
    [JSExport("longLater")] public static async Task<long?> LongLater(long? value) => await SameLater(value);

    [JSExport("double")] public static double? Double(double? value) => Same(value);
    [JSExport("doubleLater")] public static async Task<double?> DoubleLater(double? value) => await SameLater(value);

    [JSExport("date")] public static DateTime Date(DateTime value) => Same(value);
    [JSExport("dateLater")] public static async Task<DateTime> DateLater(DateTime value) => await SameLater(value);

    [JSExport("maybeDate")] public static DateTime? MaybeDate(DateTime? value) => Same(value);
    [JSExport("maybeDateLater")] public static async Task<DateTime?> MaybeDateLater(DateTime? value) => await SameLater(value);

    [JSExport("bytes")] public static byte[]? Bytes(byte[]? value) => Same(value);
    [JSExport("bytesLater")] public static async Task<byte[]?> BytesLater(byte[]? value) => await SameLater(value);

    [JSExport("sBytes")] public static sbyte[]? SBytes(sbyte[]? value) => Same(value);
    [JSExport("sBytesLater")] public static async Task<sbyte[]?> SBytesLater(sbyte[]? value) => await SameLater(value);

    [JSExport("shorts")] public static short[]? Shorts(short[]? value) => Same(value);
    [JSExport("shortsLater")] public static async Task<short[]?> ShortsLater(short[]? value) => await SameLater(value);

    [JSExport("uShorts")] public static ushort[]? UShorts(ushort[]? value) => Same(value);
    [JSExport("uShortsLater")] public static async Task<ushort[]?> UShortsLater(ushort[]? value) => await SameLater(value);

    [JSExport("ints")] public static int[]? Ints(int[]? value) => Same(value);
    [JSExport("intsLater")] public static async Task<int[]?> IntsLater(int[]? value) => await SameLater(value);

    [JSExport("uInts")] public static uint[]? UInts(uint[]? value) => Same(value);
    [JSExport("uIntsLater")] public static async Task<uint[]?> UIntsLater(uint[]? value) => await SameLater(value);

    [JSExport("longs")] public static long[]? Longs(long[]? value) => Same(value);
    [JSExport("longsLater")] public static async Task<long[]?> LongsLater(long[]? value) => await SameLater(value);

    [JSExport("uLongs")] public static ulong[]? ULongs(ulong[]? value) => Same(value);
    [JSExport("uLongsLater")] public static async Task<ulong[]?> ULongsLater(ulong[]? value) => await SameLater(value);

    [JSExport("floats")] public static float[]? Floats(float[]? value) => Same(value);
    [JSExport("floatsLater")] public static async Task<float[]?> FloatsLater(float[]? value) => await SameLater(value);

    [JSExport("doubles")] public static double[]? Doubles(double[]? value) => Same(value);
    [JSExport("doublesLater")] public static async Task<double[]?> DoublesLater(double[]? value) => await SameLater(value);

    [JSExport("strings")] public static string?[]? Strings(string?[]? value) => Same(value);
    [JSExport("stringsLater")] public static async Task<string?[]?> StringsLater(string?[]? value) => await SameLater(value);

    [JSExport("objects")] public static JSObject?[]? Objects(JSObject?[]? value) => Same(value);
    [JSExport("objectsLater")] public static async Task<JSObject?[]?> ObjectsLater(JSObject?[]? value) => await SameLater(value);

    [JSExport("anys")] public static object?[]? Anys(object?[]? value) => Same(value);
    [JSExport("anysLater")] public static async Task<object?[]?> AnysLater(object?[]? value) => await SameLater(value);

    [JSExport("any")] public static object? Any(object? value) => Same(value);
    [JSExport("anyLater")] public static async Task<object?> AnyLater(object? value) => await SameLater(value);

    [JSExport("error")] public static Exception? Error(Exception? value) => Same(value);
    [JSExport("errorLater")] public static async Task<Exception?> ErrorLater(Exception? value) => await SameLater(value);
}

// Memory JavaScript reads and writes in place, the properties of an object, and the modules by name.
public static class Views
{
    [JSImport("negate", "behavior.host")] private static extern void Negate(Span<short> values);
    [JSImport("negate", "behavior.host")] private static extern void Negate(Span<double> values);
    [JSImport("sum", "behavior.host")] private static extern double Sum(ReadOnlySpan<int> values);
    [JSImport("negateLater", "behavior.host")]
    private static extern Task<bool> NegateLater([JSMarshalAs<JSType.MemoryView>] ArraySegment<int> values);

    [JSExport("spans")]
    public static string Spans()
    {
        Span<short> shorts = [1, 2, 3];
        var doubles = new double[] { 1.5, 2.5, 3.5 };
        Negate(shorts);
        Negate(doubles.AsSpan(1, 1));
        Negate(Span<double>.Empty);
        return string.Join(",", shorts.ToArray()) + ";" + string.Join(",", doubles) + ";" + Sum([4, 5]);
    }

    [JSExport("segment")]
    public static async Task<string> Segment()
    {
        var values = new[] { 1, 2, 3, 4 };
        var disposed = await NegateLater(new ArraySegment<int>(values, 1, 2));
        return string.Join(",", values) + ";" + disposed;
    }

    [JSExport("properties")]
    public static string Properties(JSObject target)
    {
        target.SetProperty("flag", !target.GetPropertyAsBoolean("flag"));
        target.SetProperty("count", target.GetPropertyAsInt32("count") + 1);
        target.SetProperty("ratio", target.GetPropertyAsDouble("ratio") * 2);
        target.SetProperty("name", target.GetPropertyAsString("name") + "!");
        target.SetProperty("bytes", target.GetPropertyAsByteArray("bytes"));
        using (var nested = target.GetPropertyAsJSObject("nested"))
        {
            target.SetProperty("same", nested);
        }
        return target.HasProperty("count") + "," + target.HasProperty("missing") + "," + target.GetTypeOfProperty("nested") + ","
            + target.GetPropertyAsInt32("missing") + "," + (target.GetPropertyAsString("missing") is null);
    }

    [JSExport("modulesByName")]
    public static async Task<string> ModulesByName()
    {
        using var module = await JSHost.ImportAsync("behavior.host", "./host.mjs");
        using var global = JSHost.GlobalThis;
        return module.GetTypeOfProperty("same") + "," + global.GetTypeOfProperty("Math");
    }

    // A .NET object that has no JavaScript form crosses as an object only C# can read.
    [JSExport("managed")]
    public static object Managed(int value) => new Holder(value);

    [JSExport("managedValue")]
    public static int ManagedValue(object value) => ((Holder)value).Value;

    private sealed record Holder(int Value);
}
