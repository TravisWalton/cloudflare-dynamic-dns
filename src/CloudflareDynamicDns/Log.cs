namespace CloudflareDynamicDns
{
    internal static class Log
    {
        public static void Info(string message) =>
            Console.WriteLine($"{Timestamp()} {message}");

        public static void Error(string message) =>
            Console.Error.WriteLine($"{Timestamp()} ERROR {message}");

        private static string Timestamp() => DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss'Z'");
    }
}
