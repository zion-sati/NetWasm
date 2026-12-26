using System.Runtime.InteropServices;

// The module exports each method marked [UnmanagedCallersOnly] under the name EntryPoint gives. There is no Main.
public static unsafe class Program
{
    [UnmanagedCallersOnly(EntryPoint = "add")]
    public static int Add(int left, int right) => left + right;

    // The host writes the numbers into the module's memory and passes their address.
    [UnmanagedCallersOnly(EntryPoint = "sum")]
    public static int Sum(int* values, int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
        {
            total += values[i];
        }
        return total;
    }
}
