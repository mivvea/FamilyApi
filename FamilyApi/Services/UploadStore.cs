namespace FamilyApi.Services
{
    // Files may only be read or deleted inside the Uploads folder
    public static class UploadStore
    {
        public static bool Contains(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            var root = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Uploads"));
            return Path.GetFullPath(path).StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        public static void Delete(string? path)
        {
            if (!string.IsNullOrEmpty(path) && Contains(path) && File.Exists(path))
                File.Delete(path);
        }
    }
}
