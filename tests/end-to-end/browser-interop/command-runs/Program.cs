// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

// Each way a run() can go, chosen by its first argument, with a Main that returns at once and with one that waits.
public static class Program
{
    [JSImport("twice", "app.host")]
    private static extern int Twice(int value);

    [JSImport("callBack", "app.host")]
    private static extern int CallBack(Func<int, int> callback);

#if ASYNCHRONOUS_MAIN
    [JSImport("later", "app.host")]
    private static extern Task<int> Later(int value);

    public static async Task<int> Main(string[] args)
    {
        // JavaScript alone wakes the program here, and then its own timer.
        if (await Later(3) != 3) return 100;
        await Task.Delay(1);
        await Task.Yield();
        return Run(args);
    }
#else
    public static int Main(string[] args) => Run(args);
#endif

    private static int Run(string[] args)
    {
        switch (args.Length == 0 ? "" : args[0])
        {
            case "":
                Console.WriteLine("no arguments");
                return 0;
            case "describe":
                Console.WriteLine(string.Join("|", args) + " " + Environment.GetEnvironmentVariable("FROM_BUILD") + " "
                    + Environment.GetEnvironmentVariable("FROM_PAGE"));
                Console.Error.WriteLine("to standard error");
                Console.Write("unfinished line");
                return Twice(21);
            case "call-back":
                return CallBack(value => value + 1);
            case "input":
                return Console.In.ReadToEnd().Length;
            case "read":
                Console.WriteLine(File.ReadAllText(args[1]));
                return 0;
            case "exit":
                try
                {
                    Environment.Exit(5);
                }
                finally
                {
                    Console.WriteLine("Environment.Exit runs no finally block");
                }

                return 1;
            case "throw":
                throw new InvalidOperationException("thrown on purpose");
            case "recurse":
                return Recurse(0);
            default:
                return 101;
        }
    }

    private static int Recurse(int depth) => depth < 0 ? depth : Recurse(depth + 1) + 1;
}
