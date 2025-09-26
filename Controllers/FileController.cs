// Controllers/FileController.cs
using Microsoft.AspNetCore.Mvc;
using MusicStreamingAPI.Data;
using MusicStreamingAPI.Models;

namespace MusicStreamingAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FileController : ControllerBase
    {
        private readonly MusicDbContext _context;
        private readonly string _uploadPath;

        public FileController(MusicDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _uploadPath = Path.Combine(environment.ContentRootPath, "uploads");
            
            // Create uploads directory if it doesn't exist
            if (!Directory.Exists(_uploadPath))
            {
                Directory.CreateDirectory(_uploadPath);
            }
        }

        [HttpPost("upload")]
        public async Task<ActionResult<Track>> UploadFile(IFormFile file, [FromForm] string title, [FromForm] string artist, [FromForm] string album = "", [FromForm] int userId = 1)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("No file uploaded");
            }

            // Check if it's an audio file
            var allowedExtensions = new[] { ".mp3", ".wav", ".m4a", ".flac" };
            var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
            
            if (!allowedExtensions.Contains(fileExtension))
            {
                return BadRequest("Only audio files are allowed (.mp3, .wav, .m4a, .flac)");
            }

            // Verify user exists
            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return BadRequest("Invalid user ID");
            }

            // Generate unique filename
            var uniqueFileName = $"{Guid.NewGuid()}{fileExtension}";
            var filePath = Path.Combine(_uploadPath, uniqueFileName);

            // Save file to disk
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // Create track record
            var track = new Track
            {
                Title = title,
                Artist = artist,
                Album = album,
                FileName = file.FileName,
                FilePath = filePath,
                FileSize = file.Length,
                UserId = userId, // ADD THIS LINE - Associates track with user
                CreatedAt = DateTime.UtcNow
            };

            _context.Tracks.Add(track);
            await _context.SaveChangesAsync();

            return CreatedAtAction("GetTrack", "Tracks", new { id = track.Id }, track);
        }
    }
}