namespace bitirme_projesi.Services
{
    public sealed class MediaStorage
    {
        private readonly IWebHostEnvironment _env;

        public MediaStorage(IWebHostEnvironment env, IConfiguration config)
        {
            _env = env;
            var configured = config["Storage:Root"];
            Root = string.IsNullOrWhiteSpace(configured)
                ? Path.GetFullPath(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"))
                : Path.GetFullPath(configured);

            Directory.CreateDirectory(Path.Combine(Root, "images"));
        }

        public string Root { get; }

        public bool IsSeparateFromWebRoot
        {
            get
            {
                var webRoot = _env.WebRootPath;
                if (string.IsNullOrWhiteSpace(webRoot))
                    return true;

                return !string.Equals(
                    Path.GetFullPath(webRoot),
                    Root,
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        public IEnumerable<string> SearchRoots()
        {
            yield return Root;

            var webRoot = _env.WebRootPath;
            if (string.IsNullOrWhiteSpace(webRoot))
                yield break;

            var fullWebRoot = Path.GetFullPath(webRoot);
            if (!string.Equals(fullWebRoot, Root, StringComparison.OrdinalIgnoreCase))
                yield return fullWebRoot;
        }
    }
}
