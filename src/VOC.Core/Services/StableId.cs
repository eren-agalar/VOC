namespace VOC.Core.Services;

public static class StableId
{
    /// <summary>FNV-1a 64 bit; süreçler arası kararlı.</summary>
    public static string Of(string s)
    {
        ulong h = 14695981039346656037UL;
        foreach (var c in s) { h ^= c; h *= 1099511628211UL; }
        return h.ToString("x16");
    }
}
