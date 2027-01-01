using System.Runtime.InteropServices;

public static class Program
{
    // What `wasmtime run -Sp3` calls. It returns 0 when it succeeded and 1 when it failed.
    [UnmanagedCallersOnly(EntryPoint = "wasi:cli/run@0.3.2#run")]
    public static int Run()
    {
        return Wasi.Write("42\n"u8) ? 0 : 1;
    }
}
