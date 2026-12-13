using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FamilyApi.Controllers
{
    [ApiController]
    [Route("[controller]")]
    [Authorize]
    public class MusicController : ControllerBase
    {
        private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
        {
            [".mp3"] = "audio/mpeg",
            [".m4a"] = "audio/mp4"
        };

        private readonly string _folder =
            Path.Combine(Directory.GetCurrentDirectory(), "Uploads", "music");

        [HttpGet]
        public IActionResult List()
        {
            Directory.CreateDirectory(_folder);
            var names = Directory.GetFiles(_folder)
                .Where(file => Types.ContainsKey(Path.GetExtension(file)))
                .Select(Path.GetFileName);
            return Ok(names);
        }

        [HttpGet("{name}")]
        public IActionResult Get(string name)
        {
            // GetFileName stops requests from reaching outside the music folder
            var path = Path.Combine(_folder, Path.GetFileName(name));
            if (!Types.TryGetValue(Path.GetExtension(path), out var type) || !System.IO.File.Exists(path))
                return NotFound();

            return PhysicalFile(path, type);
        }
    }
}
