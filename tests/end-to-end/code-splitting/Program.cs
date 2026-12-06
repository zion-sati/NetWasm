// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading.Tasks;
using NetWasm.Splitting;

// Code splitting under Node (run_code_splitting.py): the shared code (Slice.cs) run from the command line. "all" uses
// both pieces; "main" uses neither, so it runs with both piece files deleted; "reports" uses only that piece, so it
// runs with the editor's deleted; "missing" uses the reports piece after its file was deleted, and reports the
// failure, then retries.
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var mode = args.Length > 0 ? args[0] : "all";
        Console.WriteLine($"split={LazyModule.IsSplit}");
        Console.WriteLine($"main={Slice.MainWork(10)}");
        switch (mode)
        {
            case "main":
                return 0;
            case "reports":
                Console.WriteLine(await Slice.OpenReports(4));
                return 0;
            case "missing":
                for (var attempt = 1; attempt <= 2; attempt++)
                {
                    try
                    {
                        Console.WriteLine(await Slice.OpenReports(4));
                    }
                    catch (Exception exception)
                    {
                        Console.WriteLine($"attempt {attempt}: {exception.GetType().Name}");
                    }
                }
                return 0;
            default:
                Console.WriteLine(await Slice.OpenReports(4));
                Console.WriteLine(await Slice.OpenReports(4));
                var both = await Task.WhenAll(Slice.OpenEditor("hello world hello"), Slice.OpenEditor("again"));
                Console.WriteLine($"editor={both[0]},{both[1]}");
                return 0;
        }
    }
}
